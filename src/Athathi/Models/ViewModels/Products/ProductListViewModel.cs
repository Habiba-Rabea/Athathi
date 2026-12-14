using Athathi.Models.ViewModels.Shared;

namespace Athathi.Models.ViewModels.Products;

// Everything the catalog page needs: the filter, one page of products and the paging numbers.
public class ProductListViewModel
{
    public ProductFilterViewModel Filter { get; set; } = new();
    public IReadOnlyList<ProductCardViewModel> Items { get; set; } = Array.Empty<ProductCardViewModel>();
    public IReadOnlyList<CategoryOptionViewModel> Categories { get; set; } = Array.Empty<CategoryOptionViewModel>();
    public PaginationViewModel Pagination { get; set; } = new();
}

// One product card in the list.
public class ProductCardViewModel
{
    public Guid Id { get; set; }
    public Guid? DefaultVariantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? PrimaryImageUrl { get; set; }
    public decimal StartingPrice { get; set; }   // the cheapest variant
    public decimal AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public string VendorName { get; set; } = string.Empty;

    // Added for the new catalog cards.
    public Guid VendorProfileId { get; set; }
    public bool IsCustomizable { get; set; }
    public bool IsNew { get; set; }
    public bool InStock { get; set; }            // at least one variant has stock
}

// One entry of the category drop-down.
public class CategoryOptionViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
