using Athathi.Models.Entities.Catalog;
using Athathi.Models.Entities.Identity;

namespace Athathi.Models.ViewModels.Home;

public class HomeIndexViewModel
{
    public List<VendorProfile> FeaturedWorkshops { get; init; } = [];
    public List<Product> FeaturedProducts { get; init; } = [];
}
