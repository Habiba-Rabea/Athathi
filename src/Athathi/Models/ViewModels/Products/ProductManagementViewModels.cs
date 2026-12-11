using Athathi.Models.Enums;

namespace Athathi.Models.ViewModels.Products;

// Vendor > My products: the store's products in every status.
public class VendorProductListViewModel
{
    public IReadOnlyList<VendorProductListItemViewModel> Items { get; set; } = Array.Empty<VendorProductListItemViewModel>();
}

public class VendorProductListItemViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public ProductStatus Status { get; set; }
    public decimal StartingPrice { get; set; }
    public int TotalStock { get; set; }
    public int VariantCount { get; set; }
    public string? ImageUrl { get; set; }
    public string? ModerationNote { get; set; }
    public DateTime UpdatedAt { get; set; }
}

// Admin > Products: the moderation list, filtered by status.
public class AdminProductListViewModel
{
    public ProductStatus? Filter { get; set; }   // null = all
    public IReadOnlyList<AdminProductListItemViewModel> Items { get; set; } = Array.Empty<AdminProductListItemViewModel>();
}

public class AdminProductListItemViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string VendorName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public ProductStatus Status { get; set; }
    public decimal StartingPrice { get; set; }
    public int VariantCount { get; set; }
    public string? ModerationNote { get; set; }
    public DateTime CreatedAt { get; set; }
}

// The categories page: all active categories, each linking to its products in the catalog.
public class CategoryIndexViewModel
{
    public IReadOnlyList<CategoryOptionViewModel> Categories { get; set; } = Array.Empty<CategoryOptionViewModel>();
}

// Vendor > Variants: the colors/sizes of one product with price and stock.
public class VariantListViewModel
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public ProductStatus ProductStatus { get; set; }
    public IReadOnlyList<VariantRowViewModel> Items { get; set; } = Array.Empty<VariantRowViewModel>();
}

public class VariantRowViewModel
{
    public Guid Id { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string ColorName { get; set; } = string.Empty;
    public string ColorHex { get; set; } = string.Empty;
    public decimal Width { get; set; }
    public decimal Height { get; set; }
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
}
