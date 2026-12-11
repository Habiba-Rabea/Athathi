using Athathi.Data;
using Athathi.Helpers;
using Athathi.Models.Entities.Catalog;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Products;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

// Search, view, create and moderate products.
// Public pages only see Published products; vendors see their own; the admin sees every status.
public class ProductService : IProductService
{
    private readonly ApplicationDbContext _db;
    public ProductService(ApplicationDbContext db) => _db = db;

    public async Task<PagedResult<Product>> SearchAsync(ProductFilterViewModel filter, int pageSize = 12)
    {
        var query = _db.Products.AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.VendorProfile)
            .Include(p => p.Images)
            .Include(p => p.Variants)
            .Where(p => p.Status == ProductStatus.Published && p.Category.IsActive);

        if (!string.IsNullOrWhiteSpace(filter.SearchText))
        {
            var text = filter.SearchText.Trim();
            query = query.Where(p => p.Name.Contains(text) || p.Description.Contains(text));
        }
        if (filter.CategoryId is { } categoryId)
            query = query.Where(p => p.CategoryId == categoryId);
        if (filter.MinPrice is { } min)
            query = query.Where(p => p.Variants.Any(v => v.Price >= min));
        if (filter.MaxPrice is { } max)
            query = query.Where(p => p.Variants.Any(v => v.Price <= max));

        return await query.OrderByDescending(p => p.CreatedAt).ToPagedAsync(filter.Page, pageSize);
    }

    public Task<Product?> GetAsync(Guid id) =>
        _db.Products.AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.VendorProfile)
            .Include(p => p.Images)
            .Include(p => p.Variants)
            .Include(p => p.Reviews.Where(r => r.Status == ReviewStatus.Approved)).ThenInclude(r => r.User)
            .FirstOrDefaultAsync(p => p.Id == id);

    public async Task<Guid> CreateAsync(Guid vendorProfileId, Product product)
    {
        if (!await _db.VendorProfiles.AnyAsync(v => v.Id == vendorProfileId))
            throw new InvalidOperationException("Store not found.");
        if (string.IsNullOrWhiteSpace(product.Name))
            throw new InvalidOperationException("The product name is required.");
        if (!await _db.Categories.AnyAsync(c => c.Id == product.CategoryId && c.IsActive))
            throw new InvalidOperationException("Choose an active category.");
        if (product.Variants.Count == 0)
            throw new InvalidOperationException("A product needs at least one variant.");

        foreach (var variant in product.Variants)
        {
            var error = ValidateVariant(variant);
            if (error is not null) throw new InvalidOperationException(error);
            if (await _db.ProductVariants.AnyAsync(v => v.Sku == variant.Sku))
                throw new InvalidOperationException($"The SKU '{variant.Sku}' is already used by another variant.");
        }

        if (product.Id == Guid.Empty) product.Id = Guid.NewGuid();
        product.VendorProfileId = vendorProfileId;
        product.Status = ProductStatus.Draft;
        product.CreatedAt = product.UpdatedAt = DateTime.UtcNow;

        _db.Products.Add(product);
        await _db.SaveChangesAsync();
        return product.Id;
    }

    public async Task UpdateAsync(Product product)
    {
        var existing = await _db.Products.FirstOrDefaultAsync(p => p.Id == product.Id)
            ?? throw new InvalidOperationException("Product not found.");
        if (!await _db.Categories.AnyAsync(c => c.Id == product.CategoryId && c.IsActive))
            throw new InvalidOperationException("Choose an active category.");

        existing.Name = product.Name.Trim();
        existing.Description = product.Description;
        existing.CategoryId = product.CategoryId;
        existing.IsCustomizable = product.IsCustomizable;
        // Any change to a published product must be reviewed again.
        if (existing.Status == ProductStatus.Published) existing.Status = ProductStatus.PendingApproval;
        existing.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    public async Task SetStatusAsync(Guid id, ProductStatus status, string? moderationNote = null)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id)
            ?? throw new InvalidOperationException("Product not found.");

        product.Status = status;
        product.ModerationNote = string.IsNullOrWhiteSpace(moderationNote) ? null : moderationNote.Trim();
        product.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<Product>> ListForVendorAsync(Guid vendorProfileId) =>
        await _db.Products.AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Images)
            .Include(p => p.Variants)
            .Where(p => p.VendorProfileId == vendorProfileId)
            .OrderByDescending(p => p.UpdatedAt)
            .ToListAsync();

    public async Task<IReadOnlyList<Product>> ListForAdminAsync(ProductStatus? status) =>
        await _db.Products.AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.VendorProfile)
            .Include(p => p.Images)
            .Include(p => p.Variants)
            .Where(p => status == null || p.Status == status)
            .OrderBy(p => p.Status).ThenByDescending(p => p.UpdatedAt)
            .ToListAsync();

    public Task<bool> IsOwnedByVendorAsync(Guid productId, Guid vendorProfileId) =>
        _db.Products.AnyAsync(p => p.Id == productId && p.VendorProfileId == vendorProfileId);

    public async Task<(bool Ok, string? Error)> AddVariantAsync(Guid vendorProfileId, Guid productId, ProductVariant variant)
    {
        if (!await IsOwnedByVendorAsync(productId, vendorProfileId)) return (false, "Product not found.");
        var error = ValidateVariant(variant);
        if (error is not null) return (false, error);
        if (await _db.ProductVariants.AnyAsync(v => v.Sku == variant.Sku))
            return (false, $"The SKU '{variant.Sku}' is already used by another variant.");

        variant.ProductId = productId;
        _db.ProductVariants.Add(variant);
        await TouchProductAsync(productId);
        await _db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> UpdateVariantAsync(Guid vendorProfileId, Guid variantId, ProductVariant values)
    {
        var variant = await _db.ProductVariants.Include(v => v.Product)
            .FirstOrDefaultAsync(v => v.Id == variantId);
        if (variant is null || variant.Product.VendorProfileId != vendorProfileId) return (false, "Variant not found.");

        var error = ValidateVariant(values);
        if (error is not null) return (false, error);
        if (await _db.ProductVariants.AnyAsync(v => v.Sku == values.Sku && v.Id != variantId))
            return (false, $"The SKU '{values.Sku}' is already used by another variant.");

        variant.Sku = values.Sku.Trim();
        variant.ColorName = values.ColorName.Trim();
        variant.ColorHex = values.ColorHex.Trim();
        variant.Width = values.Width;
        variant.Height = values.Height;
        variant.Price = values.Price;
        variant.StockQuantity = values.StockQuantity;
        await TouchProductAsync(variant.ProductId);
        await _db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> DeleteVariantAsync(Guid vendorProfileId, Guid variantId)
    {
        var variant = await _db.ProductVariants.Include(v => v.Product)
            .FirstOrDefaultAsync(v => v.Id == variantId);
        if (variant is null || variant.Product.VendorProfileId != vendorProfileId) return (false, "Variant not found.");
        if (await _db.OrderItems.AnyAsync(i => i.ProductVariantId == variantId))
            return (false, "This variant is used in orders, so it can't be deleted. Set its stock to 0 instead.");
        if (await _db.StockReservations.AnyAsync(r => r.ProductVariantId == variantId && r.Status == StockReservationStatus.Active))
            return (false, "This variant is reserved by a customer right now.");

        _db.ProductVariants.Remove(variant);
        await TouchProductAsync(variant.ProductId);
        await _db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> AddImageAsync(Guid vendorProfileId, Guid productId, string imageUrl, bool isPrimary)
    {
        if (!await IsOwnedByVendorAsync(productId, vendorProfileId)) return (false, "Product not found.");

        var images = await _db.ProductImages.Where(i => i.ProductId == productId).ToListAsync();
        if (isPrimary)
            foreach (var image in images) image.IsPrimary = false;

        _db.ProductImages.Add(new ProductImage
        {
            ProductId = productId,
            ImageUrl = imageUrl,
            IsPrimary = isPrimary || images.Count == 0,
            DisplayOrder = images.Count == 0 ? 0 : images.Max(i => i.DisplayOrder) + 1
        });
        await TouchProductAsync(productId);
        await _db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> DeleteImageAsync(Guid vendorProfileId, Guid imageId)
    {
        var image = await _db.ProductImages.Include(i => i.Product).FirstOrDefaultAsync(i => i.Id == imageId);
        if (image is null || image.Product.VendorProfileId != vendorProfileId) return (false, "Image not found.");

        var wasPrimary = image.IsPrimary;
        _db.ProductImages.Remove(image);
        await _db.SaveChangesAsync();

        // If the main picture was removed, promote the next one.
        if (wasPrimary)
        {
            var next = await _db.ProductImages.Where(i => i.ProductId == image.ProductId).OrderBy(i => i.DisplayOrder).FirstOrDefaultAsync();
            if (next is not null) { next.IsPrimary = true; await _db.SaveChangesAsync(); }
        }
        return (true, null);
    }

    private async Task TouchProductAsync(Guid productId)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId);
        if (product is not null) product.UpdatedAt = DateTime.UtcNow;
    }

    private static string? ValidateVariant(ProductVariant variant)
    {
        if (string.IsNullOrWhiteSpace(variant.Sku)) return "The SKU is required.";
        if (variant.Sku.Trim().Length > 50) return "The SKU is too long (50 characters maximum).";
        if (string.IsNullOrWhiteSpace(variant.ColorName)) return "The color name is required.";
        if (string.IsNullOrWhiteSpace(variant.ColorHex) || variant.ColorHex.Trim().Length != 7 || !variant.ColorHex.Trim().StartsWith('#'))
            return "The color has to be written as a hex value, for example #8b5e34.";
        if (variant.Price < 0) return "The price can't be negative.";
        if (variant.Width < 0 || variant.Height < 0) return "The dimensions can't be negative.";
        if (variant.StockQuantity < 0) return "The stock can't be negative.";
        return null;
    }
}
