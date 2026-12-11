using System.Security.Claims;
using Athathi.Filters;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Vendor.Controllers;

// What the platform owes the store, after commission.
[Area("Vendor")]
[Authorize(Roles = nameof(UserRole.Vendor))]
[ServiceFilter(typeof(VendorVerificationFilter))]
public class PayoutsController : Controller
{
    private readonly IOrderService _orders;
    private readonly IVendorService _vendors;

    public PayoutsController(IOrderService orders, IVendorService vendors) { _orders = orders; _vendors = vendors; }

    public async Task<IActionResult> Index()
    {
        var vendor = await _vendors.GetByUserAsync(Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!));
        if (vendor is null) return NotFound();
        return View(await _orders.ListPayoutsAsync(vendor.Id));
    }
}
