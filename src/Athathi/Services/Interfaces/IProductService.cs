using Athathi.Helpers;
using Athathi.Models.Entities.Catalog;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Products;

namespace Athathi.Services.Interfaces;

// Search, view, create and moderate products.
public interface IProductService
{
    Task<PagedResult<Product>> SearchAsync(ProductFilterViewModel filter, int pageSize = 12);
    Task<Product?> GetAsync(Guid id);
    Task<Guid> CreateAsync(Guid vendorProfileId, Product product);
    Task UpdateAsync(Product product);
    Task SetStatusAsync(Guid id, ProductStatus status, string? moderationNote = null);

    // The vendor's own products and the admin's moderation list (all statuses).
    Task<IReadOnlyList<Product>> ListForVendorAsync(Guid vendorProfileId);
    Task<IReadOnlyList<Product>> ListForAdminAsync(ProductStatus? status);
    Task<bool> IsOwnedByVendorAsync(Guid productId, Guid vendorProfileId);

    // Variants: colors, sizes, price and stock.
    Task<(bool Ok, string? Error)> AddVariantAsync(Guid vendorProfileId, Guid productId, ProductVariant variant);
    Task<(bool Ok, string? Error)> UpdateVariantAsync(Guid vendorProfileId, Guid variantId, ProductVariant values);
    Task<(bool Ok, string? Error)> DeleteVariantAsync(Guid vendorProfileId, Guid variantId);

    // Images of the product.
    Task<(bool Ok, string? Error)> AddImageAsync(Guid vendorProfileId, Guid productId, string imageUrl, bool isPrimary);
    Task<(bool Ok, string? Error)> DeleteImageAsync(Guid vendorProfileId, Guid imageId);
}
