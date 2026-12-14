using Athathi.Data;
using Athathi.Models.Entities.Catalog;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Entities.ReviewsReports;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Home;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Athathi.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;

    public HomeController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var approved = VendorVerificationStatus.Approved;

        // Best rated workshops first, then the newest ones.
        var workshops = await _db.VendorProfiles.AsNoTracking()
            .Where(v => v.VerificationStatus == approved && v.IsActive)
            .OrderByDescending(v => v.AverageRating)
            .ThenByDescending(v => v.CreatedAt)
            .Take(6)
            .ToListAsync();

        var workshopIds = workshops.Select(w => w.Id).ToList();
        var workshopCounts = await _db.Products.AsNoTracking()
            .Where(p => workshopIds.Contains(p.VendorProfileId) && p.Status == ProductStatus.Published)
            .GroupBy(p => p.VendorProfileId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        // Variants are included so the card can show the "from" price.
        var products = await _db.Products.AsNoTracking()
            .Include(p => p.VendorProfile)
            .Include(p => p.Images)
            .Include(p => p.Variants)
            .Where(p => p.Status == ProductStatus.Published)
            .OrderByDescending(p => p.CreatedAt)
            .Take(8)
            .ToListAsync();

        var categories = await _db.Set<Category>().AsNoTracking()
            .Where(c => c.IsActive)
            .Select(c => new HomeCategoryViewModel
            {
                Id = c.Id,
                Name = c.Name,
                ProductCount = c.Products.Count(p => p.Status == ProductStatus.Published)
            })
            .ToListAsync();
        // Categories that have products come first; the best-stocked ones lead.
        categories = categories.OrderByDescending(c => c.ProductCount).ThenBy(c => c.Name).Take(5).ToList();

        // The hero numbers are real: they come from the database, not from the page.
        var stats = new HomeStatsViewModel
        {
            VerifiedMakers = await _db.VendorProfiles.CountAsync(v => v.VerificationStatus == approved && v.IsActive),
            PiecesDelivered = await _db.Set<OrderItem>()
                .Where(i => i.Order.OrderStatus == OrderStatus.Delivered)
                .SumAsync(i => (int?)i.Quantity) ?? 0,
            AverageRating = await _db.Set<Review>()
                .Where(r => r.Status == ReviewStatus.Approved)
                .AverageAsync(r => (double?)r.Rating) ?? 0
        };

        // Up to three good, written, approved reviews.
        var reviews = await _db.Set<Review>().AsNoTracking()
            .Where(r => r.Status == ReviewStatus.Approved && r.Rating >= 4 && r.Comment != null && r.Comment.Length >= 20)
            .OrderByDescending(r => r.CreatedAt)
            .Take(3)
            .Select(r => new { r.User.FullName, r.Rating, r.Comment, r.ProductId, ProductName = r.Product.Name })
            .ToListAsync();

        var model = new HomeIndexViewModel
        {
            FeaturedWorkshops = workshops,
            FeaturedProducts = products,
            WorkshopProductCounts = workshopCounts,
            Products = products.Select(ToTile).ToList(),
            Categories = categories,
            Stats = stats,
            Reviews = reviews.Select(r => new HomeReviewViewModel
            {
                CustomerName = ShortName(r.FullName),
                Rating = r.Rating,
                Comment = r.Comment!,
                ProductId = r.ProductId,
                ProductName = r.ProductName
            }).ToList()
        };

        return View(model);
    }

    // The language button in the header posts here: remember the choice in a cookie, then go back.
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SetLanguage(string culture, string? returnUrl = null)
    {
        if (culture is not ("en" or "ar")) culture = "en";

        Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
            new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, SameSite = SameSiteMode.Lax });

        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "~/");
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View();

    // One product -> one card. Also used by the workshop page.
    internal static ProductTileViewModel ToTile(Product p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        ImageUrl = p.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).Select(i => i.ImageUrl).FirstOrDefault(),
        VendorName = p.VendorProfile?.StoreName ?? string.Empty,
        VendorProfileId = p.VendorProfileId,
        Price = p.Variants.Count == 0 ? 0 : p.Variants.Min(v => v.Price),
        Rating = p.AverageRating,
        ReviewCount = p.ReviewCount,
        IsCustomizable = p.IsCustomizable,
        IsNew = p.CreatedAt > DateTime.UtcNow.AddDays(-14),
        DefaultVariantId = p.Variants.Where(v => v.StockQuantity > 0).OrderBy(v => v.Price).Select(v => (Guid?)v.Id).FirstOrDefault(),
        InStock = p.Variants.Any(v => v.StockQuantity > 0)
    };

    // "Ahmed Hassan Ali" -> "Ahmed H." (a review shows a first name, never the full name).
    private static string ShortName(string? fullName)
    {
        var parts = (fullName ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch { 0 => string.Empty, 1 => parts[0], _ => $"{parts[0]} {parts[^1][0]}." };
    }
}
