using Athathi.Data;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Home;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Athathi.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;

    public HomeController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var workshops = await _db.VendorProfiles.AsNoTracking()
            .Where(v => v.VerificationStatus == VendorVerificationStatus.Approved)
            .OrderByDescending(v => v.Id)
            .Take(6)
            .ToListAsync();

        var products = await _db.Products.AsNoTracking()
            .Include(p => p.VendorProfile)
            .Include(p => p.Images)
            .Where(p => p.Status == ProductStatus.Published)
            .OrderByDescending(p => p.Id)
            .Take(8)
            .ToListAsync();

        var model = new HomeIndexViewModel
        {
            FeaturedWorkshops = workshops,
            FeaturedProducts = products
        };

        return View(model);
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View();
}
