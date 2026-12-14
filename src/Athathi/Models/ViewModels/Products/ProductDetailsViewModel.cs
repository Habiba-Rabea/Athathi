namespace Athathi.Models.ViewModels.Products;

// The product page: the product, its pictures and the variants the customer can pick.
public class ProductDetailsViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public Guid CategoryId { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public bool IsCustomizable { get; set; }
    public decimal AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public Guid VendorProfileId { get; set; }
    public IReadOnlyList<string> ImageUrls { get; set; } = Array.Empty<string>();
    public IReadOnlyList<VariantViewModel> Variants { get; set; } = Array.Empty<VariantViewModel>();
    public IReadOnlyList<ProductReviewViewModel> Reviews { get; set; } = Array.Empty<ProductReviewViewModel>();
}

// One approved review shown under the product.
public class ProductReviewViewModel
{
    public string UserName { get; set; } = string.Empty;
    public byte Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
}

// One color/size option of the product.
public class VariantViewModel
{
    public Guid Id { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string ColorName { get; set; } = string.Empty;
    public string ColorHex { get; set; } = string.Empty;
    public decimal Width { get; set; }
    public decimal Height { get; set; }
    public decimal Price { get; set; }
    public bool InStock { get; set; }
}
