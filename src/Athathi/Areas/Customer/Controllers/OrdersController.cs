using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Customer.Controllers;

// Follow orders and confirm the delivery.
[Area("Customer")]
[Authorize(Roles = nameof(UserRole.Customer))]
public class OrdersController : Controller
{
    private readonly IOrderService _orders;

    public OrdersController(IOrderService orders) => _orders = orders;

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index() =>
        View(await _orders.ListForCustomerAsync(CurrentUserId));

    public async Task<IActionResult> Details(Guid id)
    {
        var order = await _orders.GetAsync(id);
        if (order is null || order.CustomerId != CurrentUserId) return NotFound();
        return View(order);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmDelivery(Guid id)
    {
        try
        {
            await _orders.ConfirmDeliveryAsync(id, CurrentUserId);
            TempData["Success"] = "The delivery was confirmed. Thank you!";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Details), new { id });
    }
}
