using System.Globalization;
using System.Text.Json;
using Athathi.Data;
using Athathi.Models.Entities.Catalog;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Orders;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

public class CheckoutService : ICheckoutService
{
    private readonly ApplicationDbContext _db;
    private readonly IStockService _stock;
    private readonly IConfiguration _config;
    private readonly IAddressService _addresses;
    private readonly IShippingCalculationService _shipping;

    public CheckoutService(
        ApplicationDbContext db,
        IStockService stock,
        IConfiguration config,
        IAddressService addresses,
        IShippingCalculationService shipping)
    {
        _db = db;
        _stock = stock;
        _config = config;
        _addresses = addresses;
        _shipping = shipping;
    }

    public async Task<IReadOnlyList<Guid>> PlaceOrderAsync(Guid customerId, CheckoutViewModel model)
    {
        var cart = ParseCart(model.CartJson);
        if (cart.Count == 0)
            throw new InvalidOperationException("Your cart is empty or contains invalid item IDs.");

        string city = model.ShippingCity, area = model.ShippingArea, street = model.ShippingStreet;
        string building = model.ShippingBuilding, apartment = model.ShippingApartment ?? "", details = model.ShippingDetails ?? "";
        int? governorateId = model.GovernorateId;

        if (model.AddressId is { } addressId)
        {
            var address = await _db.Addresses
                .FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == customerId)
                ?? throw new InvalidOperationException("The chosen address was not found.");
            city = address.City;
            area = address.Area;
            street = address.Street;
            building = address.BuildingNumber;
            apartment = address.ApartmentNumber ?? "";
        }

        governorateId ??= await ResolveGovernorateIdAsync(city);
        if (governorateId is null)
            throw new InvalidOperationException("Please select a governorate to calculate direct workshop shipping.");

        var requestedIds = cart.Keys.ToList();

        var variants = await _db.ProductVariants.AsNoTracking()
            .Include(v => v.Product)
            .Where(v => requestedIds.Contains(v.Id) || requestedIds.Contains(v.ProductId))
            .ToListAsync();

        var lines = new List<(ProductVariant Variant, int Quantity)>();
        foreach (var (id, quantity) in cart)
        {
            if (quantity < 1) continue;

            var variant = variants.FirstOrDefault(v => v.Id == id)
                ?? variants.Where(v => v.ProductId == id).OrderBy(v => v.Id).FirstOrDefault()
                ?? throw new InvalidOperationException("One of the items is no longer available. Please refresh your cart.");

            if (variant.Product.Status != ProductStatus.Published)
                throw new InvalidOperationException($"'{variant.Product.Name}' is no longer for sale.");
            if (variant.StockQuantity < quantity)
                throw new InvalidOperationException($"Only {variant.StockQuantity} piece(s) of '{variant.Product.Name} ({variant.ColorName})' are left.");

            lines.Add((variant, quantity));
        }

        if (lines.Count == 0)
            throw new InvalidOperationException("Your cart is empty.");

        var vendorGroups = lines.GroupBy(l => l.Variant.Product.VendorProfileId).ToList();
        var vendorIds = vendorGroups.Select(g => g.Key).ToList();

        var quotes = (await _shipping.CalculateForVendorsAsync(vendorIds, governorateId.Value))
            .ToDictionary(kv => kv.Key, kv => kv.Value);

        var unsupportedVendors = quotes.Values.Where(q => !q.IsSupported).ToList();
        if (unsupportedVendors.Count > 0)
        {
            var names = await _db.VendorProfiles.AsNoTracking()
                .Where(v => unsupportedVendors.Select(u => u.VendorProfileId).Contains(v.Id))
                .Select(v => v.StoreName)
                .ToListAsync();

            throw new InvalidOperationException(
                $"Shipping is not available for the selected governorate from: {string.Join(", ", names)}.");
        }

        var now = DateTime.UtcNow;
        var checkoutGroupId = Guid.NewGuid();
        var orders = new List<Order>();

        await using var tx = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync() : null;
        try
        {
            foreach (var vendorGroup in vendorGroups)
            {
                var quote = quotes[vendorGroup.Key];
                var vendorShippingCost = quote.ShippingFee;
                var estimatedDays = quote.EstimatedDays;

                var order = new Order
                {
                    Id = Guid.NewGuid(),
                    OrderNumber = await NextOrderNumberAsync(),
                    CheckoutGroupId = checkoutGroupId,
                    CustomerId = customerId,
                    VendorProfileId = vendorGroup.Key,
                    GovernorateId = governorateId,
                    RecipientName = model.RecipientName.Trim(),
                    RecipientPhone = model.RecipientPhone.Trim(),
                    ShippingCity = city,
                    ShippingArea = area,
                    ShippingStreet = street,
                    ShippingBuilding = building,
                    ShippingApartment = string.IsNullOrWhiteSpace(apartment) ? null : apartment,
                    ShippingDetails = string.IsNullOrWhiteSpace(details) ? null : details,
                    ShippingCost = vendorShippingCost,
                    OrderStatus = OrderStatus.Pending,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                foreach (var (variant, quantity) in vendorGroup)
                {
                    order.Items.Add(new OrderItem
                    {
                        ProductVariantId = variant.Id,
                        ProductNameSnapshot = variant.Product.Name,
                        VariantSnapshot = $"{variant.ColorName} - {variant.Width}x{variant.Height} cm",
                        UnitPrice = variant.Price,
                        Quantity = quantity
                    });
                }

                order.Shipment = new Shipment
                {
                    ShippingCompany = "Direct Vendor",
                    ShippingCost = vendorShippingCost,
                    EstimatedDaysSnapshot = estimatedDays,
                    ShippingStatus = ShipmentStatus.Preparing
                };

                order.StatusHistory.Add(new OrderStatusHistory
                {
                    NewStatus = OrderStatus.Pending,
                    Notes = "Order placed",
                    ChangedAt = now
                });

                var itemsSubtotal = order.Items.Sum(i => i.UnitPrice * i.Quantity);
                order.Payment = new Payment
                {
                    Amount = itemsSubtotal + vendorShippingCost,
                    PaymentMethod = PaymentMethod.Card,
                    PaymentStatus = PaymentStatus.Pending,
                    IdempotencyKey = "chk-" + Guid.NewGuid().ToString("N"),
                    CreatedAt = now
                };

                _db.Orders.Add(order);
                orders.Add(order);
            }

            await _db.SaveChangesAsync();

            foreach (var order in orders)
                foreach (var item in order.Items)
                    await _stock.ReserveAsync(order.Id, item.ProductVariantId!.Value, item.Quantity);

            if (tx is not null) await tx.CommitAsync();
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync();
            throw;
        }

        return orders.Select(o => o.Id).ToList();
    }

    public async Task<CheckoutPageViewModel> BuildPageAsync(Guid customerId, string? cartJson, CheckoutViewModel? form)
    {
        var addresses = await _addresses.ListAsync(customerId);
        var lines = await ReadCartLinesAsync(cartJson);

        var isArabic = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ar", StringComparison.OrdinalIgnoreCase);
        var governorates = await _db.Governorates.AsNoTracking()
            .Where(g => g.IsActive)
            .OrderBy(g => isArabic ? g.NameAr : g.NameEn)
            .Select(g => new GovernorateOptionViewModel
            {
                Id = g.Id,
                Name = isArabic ? g.NameAr : g.NameEn
            })
            .ToListAsync();

        if (form is null)
        {
            var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == customerId);
            form = new CheckoutViewModel { RecipientName = user?.FullName ?? "", RecipientPhone = user?.PhoneNumber ?? "" };
            var chosen = addresses.FirstOrDefault(a => a.IsDefault) ?? addresses.FirstOrDefault();
            if (chosen is not null)
            {
                form.AddressId = chosen.Id;
                form.ShippingCity = chosen.City;
                form.ShippingArea = chosen.Area;
                form.ShippingStreet = chosen.Street;
                form.ShippingBuilding = chosen.BuildingNumber;
                form.ShippingApartment = chosen.ApartmentNumber;
            }
        }
        else
        {
            form.AddressId = addresses.Any(a => a.Id == form.AddressId) ? form.AddressId : null;
        }

        var govId = form.GovernorateId ?? await ResolveGovernorateIdAsync(form.ShippingCity);
        if (govId is not null && governorates.Any(g => g.Id == govId.Value))
            form.GovernorateId = govId;

        var vendorShipping = new List<VendorShippingSummaryViewModel>();
        decimal totalShipping = 0m;

        if (lines.Count > 0)
        {
            var productVendors = await _db.Products.AsNoTracking()
                .Where(p => lines.Select(l => l.ProductId).Contains(p.Id))
                .Select(p => new { p.Id, p.VendorProfileId, StoreName = p.VendorProfile.StoreName })
                .ToListAsync();

            var productToVendor = productVendors.ToDictionary(x => x.Id, x => x.VendorProfileId);
            var groupedLines = lines
                .Where(l => productToVendor.ContainsKey(l.ProductId))
                .GroupBy(l => productToVendor[l.ProductId])
                .ToList();

            var vendorIds = groupedLines.Select(g => g.Key).ToList();
            var vendorNames = productVendors
                .GroupBy(x => x.VendorProfileId)
                .ToDictionary(g => g.Key, g => g.First().StoreName);

            if (govId is { } gId)
            {
                var quotes = await _shipping.CalculateForVendorsAsync(vendorIds, gId);
                foreach (var grp in groupedLines)
                {
                    var hasQuote = quotes.TryGetValue(grp.Key, out var q);
                    var isAvailable = hasQuote && q!.IsSupported;
                    var fee = isAvailable ? q!.ShippingFee : 0m;

                    vendorShipping.Add(new VendorShippingSummaryViewModel
                    {
                        VendorProfileId = grp.Key,
                        VendorName = vendorNames.GetValueOrDefault(grp.Key, grp.First().VendorName),
                        ItemsSubtotal = grp.Sum(x => x.LineTotal),
                        ShippingCost = fee,
                        EstimatedDays = isAvailable ? q!.EstimatedDays : null,
                        IsAvailable = isAvailable
                    });

                    if (isAvailable)
                        totalShipping += fee;
                }
            }
            else
            {
                foreach (var grp in groupedLines)
                {
                    vendorShipping.Add(new VendorShippingSummaryViewModel
                    {
                        VendorProfileId = grp.Key,
                        VendorName = vendorNames.GetValueOrDefault(grp.Key, grp.First().VendorName),
                        ItemsSubtotal = grp.Sum(x => x.LineTotal),
                        ShippingCost = 0m,
                        EstimatedDays = null,
                        IsAvailable = false
                    });
                }
            }
        }

        return new CheckoutPageViewModel
        {
            Form = form,
            Lines = lines,
            Addresses = addresses,
            Governorates = governorates,
            VendorShipping = vendorShipping,
            ShippingCost = totalShipping
        };
    }

    private async Task<int?> ResolveGovernorateIdAsync(string? city)
    {
        if (string.IsNullOrWhiteSpace(city)) return null;
        var normalized = city.Trim();

        return await _db.Governorates.AsNoTracking()
            .Where(g => g.IsActive && (g.NameAr == normalized || g.NameEn == normalized))
            .Select(g => (int?)g.Id)
            .FirstOrDefaultAsync();
    }

    private async Task<IReadOnlyList<CartLineViewModel>> ReadCartLinesAsync(string? cartJson)
    {
        var cart = ParseCart(cartJson);
        if (cart.Count == 0) return Array.Empty<CartLineViewModel>();

        var ids = cart.Keys.ToList();
        var variants = await _db.ProductVariants.AsNoTracking()
            .Include(v => v.Product).ThenInclude(p => p.VendorProfile)
            .Include(v => v.Product).ThenInclude(p => p.Images)
            .Where(v => (ids.Contains(v.Id) || ids.Contains(v.ProductId)) && v.Product.Status == ProductStatus.Published)
            .ToListAsync();

        var matched = new List<CartLineViewModel>();
        foreach (var (id, qty) in cart)
        {
            var v = variants.FirstOrDefault(x => x.Id == id)
                ?? variants.Where(x => x.ProductId == id).OrderBy(x => x.Id).FirstOrDefault();
            if (v is null) continue;

            matched.Add(new CartLineViewModel
            {
                VariantId = v.Id,
                ProductId = v.ProductId,
                ProductName = v.Product.Name,
                VendorName = v.Product.VendorProfile.StoreName,
                VariantText = $"{v.ColorName} - {v.Width}x{v.Height} cm",
                ColorHex = v.ColorHex,
                UnitPrice = v.Price,
                Quantity = Math.Min(qty, Math.Max(v.StockQuantity, 1)),
                StockQuantity = v.StockQuantity,
                ImageUrl = v.Product.Images.OrderByDescending(i => i.IsPrimary).Select(i => i.ImageUrl).FirstOrDefault()
            });
        }

        return matched.OrderBy(l => l.VendorName).ThenBy(l => l.ProductName).ToList();
    }

    private static Dictionary<Guid, int> ParseCart(string? json)
    {
        var result = new Dictionary<Guid, int>();
        if (string.IsNullOrWhiteSpace(json)) return result;

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array) return result;

            foreach (var item in document.RootElement.EnumerateArray())
            {
                string? rawId = null;
                if (item.TryGetProperty("v", out var v)) rawId = v.GetString();
                else if (item.TryGetProperty("variantId", out var vid)) rawId = vid.GetString();
                else if (item.TryGetProperty("id", out var idProp)) rawId = idProp.GetString();

                if (!Guid.TryParse(rawId, out var id)) continue;

                int quantity = 1;
                if (item.TryGetProperty("q", out var q) && q.TryGetInt32(out var qVal)) quantity = qVal;
                else if (item.TryGetProperty("qty", out var qtyProp) && qtyProp.TryGetInt32(out var qtyVal)) quantity = qtyVal;

                result[id] = result.GetValueOrDefault(id) + Math.Max(1, quantity);
            }
        }
        catch (JsonException)
        {
            // Malformed JSON is treated as empty.
        }

        return result;
    }

    private async Task<string> NextOrderNumberAsync()
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var number = $"ATH-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";
            if (!await _db.Orders.AnyAsync(o => o.OrderNumber == number)) return number;
        }
        return $"ATH-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
    }
}
