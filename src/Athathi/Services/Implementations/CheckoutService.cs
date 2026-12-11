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

    public CheckoutService(ApplicationDbContext db, IStockService stock, IConfiguration config, IAddressService addresses)
    {
        _db = db;
        _stock = stock;
        _config = config;
        _addresses = addresses;
    }

    public async Task<IReadOnlyList<Guid>> PlaceOrderAsync(Guid customerId, CheckoutViewModel model)
    {
        var cart = ParseCart(model.CartJson);
        if (cart.Count == 0)
            throw new InvalidOperationException("Your cart is empty or contains invalid item IDs.");

        string city = model.ShippingCity, area = model.ShippingArea, street = model.ShippingStreet;
        string building = model.ShippingBuilding, apartment = model.ShippingApartment ?? "", details = model.ShippingDetails ?? "";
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

        var requestedIds = cart.Keys.ToList();

        // Match by Variant.Id first; if none match, allow fallback by ProductId (default/first variant).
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

        decimal shippingCost = _config.GetValue("Platform:ShippingCost", 50m);
        var now = DateTime.UtcNow;
        var checkoutGroupId = Guid.NewGuid();
        var orders = new List<Order>();

        await using var tx = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync() : null;
        try
        {
            foreach (var vendorGroup in lines.GroupBy(l => l.Variant.Product.VendorProfileId))
            {
                var order = new Order
                {
                    Id = Guid.NewGuid(),
                    OrderNumber = await NextOrderNumberAsync(),
                    CheckoutGroupId = checkoutGroupId,
                    CustomerId = customerId,
                    VendorProfileId = vendorGroup.Key,
                    RecipientName = model.RecipientName.Trim(),
                    RecipientPhone = model.RecipientPhone.Trim(),
                    ShippingCity = city,
                    ShippingArea = area,
                    ShippingStreet = street,
                    ShippingBuilding = building,
                    ShippingApartment = string.IsNullOrWhiteSpace(apartment) ? null : apartment,
                    ShippingDetails = string.IsNullOrWhiteSpace(details) ? null : details,
                    ShippingCost = shippingCost,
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

                order.StatusHistory.Add(new OrderStatusHistory
                {
                    NewStatus = OrderStatus.Pending,
                    Notes = "Order placed",
                    ChangedAt = now
                });

                var subtotal = order.Items.Sum(i => i.UnitPrice * i.Quantity);
                order.Payment = new Payment
                {
                    Amount = subtotal + shippingCost,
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

        var vendorCount = lines.Select(l => l.VendorName).Distinct().Count();
        return new CheckoutPageViewModel
        {
            Form = form,
            Lines = lines,
            Addresses = addresses,
            ShippingCost = _config.GetValue("Platform:ShippingCost", 50m) * vendorCount
        };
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
