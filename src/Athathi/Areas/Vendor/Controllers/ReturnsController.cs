using System.Security.Claims;
using Athathi.Filters;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Vendor.Controllers;

// Answer the store's return requests: accept with a resolution, or reject.
[Area("Vendor")]
[Authorize(Roles = nameof(UserRole.Vendor))]
[ServiceFilter(typeof(VendorVerificationFilter))]
public class ReturnsController : Controller
{
    private readonly IReturnService _returns;
    private readonly IVendorService _vendors;

    public ReturnsController(IReturnService returns, IVendorService vendors) { _returns = returns; _vendors = vendors; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index()
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();
        return View(await _returns.ListForVendorAsync(vendor.Id));
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        var request = await _returns.GetAsync(id);
        if (vendor is null || request is null || request.Order.VendorProfileId != vendor.Id) return NotFound();
        return View(request);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Respond(Guid id, string response, ReturnResolution? resolution)
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();

        var (ok, error) = await _returns.VendorRespondAsync(id, vendor.Id, response, resolution);
        TempData[ok ? "Success" : "Error"] = ok ? "Your answer was sent to the customer." : error;
        return RedirectToAction(nameof(Details), new { id });
    }
}
