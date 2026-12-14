using System.Security.Claims;
using Athathi.Filters;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Vendor.Controllers;

// Incoming orders of the store: prepare them, ship them and print the tracking number.
[Area("Vendor")]
[Authorize(Roles = nameof(UserRole.Vendor))]
[ServiceFilter(typeof(VendorVerificationFilter))]
public class OrdersController : Controller
{
    private readonly IOrderService _orders;
    private readonly IVendorService _vendors;

    public OrdersController(IOrderService orders, IVendorService vendors) { _orders = orders; _vendors = vendors; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index()
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();
        return View(await _orders.ListForVendorAsync(vendor.Id));
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null || !await _orders.BelongsToVendorAsync(id, vendor.Id)) return NotFound();
        var order = await _orders.GetAsync(id);
        return order is null ? NotFound() : View(order);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkProcessing(Guid id)
    {
        if (!await OwnsAsync(id)) return NotFound();
        await RunAsync(() => _orders.ChangeStatusAsync(id, OrderStatus.Processing, "The vendor started preparing the order."));
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Ship(Guid id, string shippingCompany, string? trackingNumber)
    {
        if (!await OwnsAsync(id)) return NotFound();
        if (string.IsNullOrWhiteSpace(shippingCompany))
            TempData["Error"] = "The shipping company is required.";
        else
            await RunAsync(() => _orders.ShipAsync(id, shippingCompany, trackingNumber));
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(Guid id, string? reason)
    {
        if (!await OwnsAsync(id)) return NotFound();
        await RunAsync(() => _orders.ChangeStatusAsync(id, OrderStatus.Cancelled,
            string.IsNullOrWhiteSpace(reason) ? "Cancelled by the vendor." : reason));
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<bool> OwnsAsync(Guid orderId)
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        return vendor is not null && await _orders.BelongsToVendorAsync(orderId, vendor.Id);
    }

    private async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
            TempData["Success"] = "The order was updated.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
    }
}
