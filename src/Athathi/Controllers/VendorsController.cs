using Athathi.Data;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Home;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Athathi.Controllers;

// The public list of verified workshops, and one workshop's page with its products.
public class VendorsController : Controller
{
    private const int PageSize = 12;
    private readonly ApplicationDbContext _db;

    public VendorsController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? search, int page = 1)
    {
        var approved = VendorVerificationStatus.Approved;
        var query = _db.VendorProfiles.AsNoTracking().Where(v => v.VerificationStatus == approved && v.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            query = query.Where(v => v.StoreName.Contains(text) || v.Description.Contains(text) || v.Address.Contains(text));
        }

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);

        var vendors = await query
            .OrderByDescending(v => v.AverageRating).ThenBy(v => v.StoreName)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .ToListAsync();

        var ids = vendors.Select(v => v.Id).ToList();
        var counts = await _db.Products.AsNoTracking()
            .Where(p => ids.Contains(p.VendorProfileId) && p.Status == ProductStatus.Published)
            .GroupBy(p => p.VendorProfileId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        return View(new WorkshopListViewModel
        {
            Search = search,
            Page = page,
            TotalPages = totalPages,
            TotalCount = total,
            Items = vendors.Select(v => ToCard(v, counts.GetValueOrDefault(v.Id))).ToList()
        });
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var approved = VendorVerificationStatus.Approved;
        var vendor = await _db.VendorProfiles.AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == id && v.VerificationStatus == approved && v.IsActive);
        if (vendor is null) return NotFound();

        var products = await _db.Products.AsNoTracking()
            .Include(p => p.VendorProfile).Include(p => p.Images).Include(p => p.Variants)
            .Where(p => p.VendorProfileId == id && p.Status == ProductStatus.Published)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        return View(new WorkshopDetailsViewModel
        {
            Workshop = ToCard(vendor, products.Count),
            MemberSince = vendor.CreatedAt,
            Products = products.Select(HomeController.ToTile).ToList()
        });
    }

    private static WorkshopCardViewModel ToCard(Models.Entities.Identity.VendorProfile v, int productCount) => new()
    {
        Id = v.Id,
        StoreName = v.StoreName,
        Description = v.Description,
        Address = v.Address,
        LogoUrl = v.LogoUrl,
        AverageRating = v.AverageRating,
        ProductCount = productCount
    };
}
