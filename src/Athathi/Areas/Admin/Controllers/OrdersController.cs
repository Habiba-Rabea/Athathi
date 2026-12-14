using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Admin.Controllers;

// Every order on the platform, its history, and the admin's status corrections.
[Area("Admin")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class OrdersController : Controller
{
    private readonly IOrderService _orders;

    public OrdersController(IOrderService orders) => _orders = orders;

    public async Task<IActionResult> Index(OrderStatus? status)
    {
        var all = await _orders.ListForAdminAsync();
        ViewBag.Status = status;
        return View(status is null ? all : all.Where(o => o.OrderStatus == status).ToList());
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var order = await _orders.GetAsync(id);
        return order is null ? NotFound() : View(order);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(Guid id, OrderStatus status, string? notes)
    {
        try
        {
            await _orders.ChangeStatusAsync(id, status, notes);
            TempData["Success"] = "The order status was updated.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Details), new { id });
    }
}
