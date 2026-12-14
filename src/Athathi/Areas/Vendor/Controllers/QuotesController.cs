using System.Security.Claims;
using Athathi.Filters;
using Athathi.Models.Entities.CustomManufacturing;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Vendor.Controllers;

// Answer the customers' open custom requests with a price and a production time.
[Area("Vendor")]
[Authorize(Roles = nameof(UserRole.Vendor))]
[ServiceFilter(typeof(VendorVerificationFilter))]
public class QuotesController : Controller
{
    private readonly IQuoteService _quotes;
    private readonly ICustomRequestService _requests;
    private readonly IVendorService _vendors;

    public QuotesController(IQuoteService quotes, ICustomRequestService requests, IVendorService vendors)
    { _quotes = quotes; _requests = requests; _vendors = vendors; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index()
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();

        ViewBag.VendorProfileId = vendor.Id;
        ViewBag.MyQuotes = await _quotes.ListForVendorAsync(vendor.Id);
        return View(await _requests.ListOpenAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(Guid customRequestId, Quote quote)
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();

        try
        {
            await _quotes.SubmitAsync(vendor.Id, customRequestId, quote);
            TempData["Success"] = "Your quote was sent to the customer.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }
}
