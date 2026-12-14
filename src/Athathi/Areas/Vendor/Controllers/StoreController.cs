using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Vendor;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace Athathi.Areas.Vendor.Controllers;

// Vendor > My store: edit the details and the logo that customers see.
[Area("Vendor")]
[Authorize(Roles = nameof(UserRole.Vendor))]
public class StoreController : Controller
{
    private readonly IVendorService _vendors;
    private readonly IStringLocalizer<SharedResource> _t;
    public StoreController(IVendorService vendors, IStringLocalizer<SharedResource> t) { _vendors = vendors; _t = t; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();

        return View(new VendorStoreViewModel
        {
            StoreName = vendor.StoreName, Description = vendor.Description,
            Phone = vendor.Phone, Address = vendor.Address, LogoUrl = vendor.LogoUrl
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(VendorStoreViewModel model, IFormFile? logo)
    {
        if (!ModelState.IsValid) return View(model);

        var errors = await _vendors.UpdateStoreAsync(CurrentUserId, model, logo);
        if (errors.Count > 0)
        {
            foreach (var e in errors) ModelState.AddModelError(string.Empty, e);
            return View(model);
        }

        TempData["Success"] = _t["Store details saved."].Value;
        return RedirectToAction(nameof(Index));
    }
}
