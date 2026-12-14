using Athathi.Models.Entities.Catalog;
using Athathi.Models.Entities.Identity;

namespace Athathi.Models.ViewModels.Home;

// Everything the home page needs. Each block is optional: an empty list simply hides that section.
public class HomeIndexViewModel
{
    // Kept from the first version, so other code that reads them keeps working.
    public List<VendorProfile> FeaturedWorkshops { get; init; } = [];
    public List<Product> FeaturedProducts { get; init; } = [];

    // New: the real numbers, the categories and the approved reviews shown on the page.
    public HomeStatsViewModel Stats { get; init; } = new();
    public List<HomeCategoryViewModel> Categories { get; init; } = [];
    public List<ProductTileViewModel> Products { get; init; } = [];
    public Dictionary<Guid, int> WorkshopProductCounts { get; init; } = [];
    public List<HomeReviewViewModel> Reviews { get; init; } = [];
}

// The numbers in the hero. A value of 0 means "do not show it yet".
public class HomeStatsViewModel
{
    public int VerifiedMakers { get; init; }
    public int PiecesDelivered { get; init; }
    public double AverageRating { get; init; }   // 0 when there are no approved reviews
}

// One category tile ("Shop by room").
public class HomeCategoryViewModel
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public int ProductCount { get; init; }
}

// One product card (home page and workshop page).
public class ProductTileViewModel
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? ImageUrl { get; init; }
    public string VendorName { get; init; } = string.Empty;
    public Guid VendorProfileId { get; init; }
    public decimal Price { get; init; }          // the cheapest variant, 0 when there is none
    public decimal Rating { get; init; }
    public int ReviewCount { get; init; }
    public bool IsCustomizable { get; init; }
    public bool IsNew { get; init; }
    public Guid? DefaultVariantId { get; init; } // the cheapest variant that is in stock; null = cannot be added to the cart
    public bool InStock { get; init; }
}

// One approved customer review.
public class HomeReviewViewModel
{
    public string CustomerName { get; init; } = string.Empty;   // first name + initial only
    public byte Rating { get; init; }
    public string Comment { get; init; } = string.Empty;
    public Guid ProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;
}

// ----- Workshops (public pages) -----

public class WorkshopCardViewModel
{
    public Guid Id { get; init; }
    public string StoreName { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public string? LogoUrl { get; init; }
    public decimal AverageRating { get; init; }
    public int ProductCount { get; init; }
}

public class WorkshopListViewModel
{
    public string? Search { get; init; }
    public int Page { get; init; } = 1;
    public int TotalPages { get; init; } = 1;
    public int TotalCount { get; init; }
    public List<WorkshopCardViewModel> Items { get; init; } = [];
}

public class WorkshopDetailsViewModel
{
    public WorkshopCardViewModel Workshop { get; init; } = new();
    public DateTime MemberSince { get; init; }
    public List<ProductTileViewModel> Products { get; init; } = [];
}
