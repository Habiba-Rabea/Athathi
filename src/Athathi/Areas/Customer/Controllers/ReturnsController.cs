using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Returns;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Customer.Controllers;

// Ask to return pieces of a delivered order, follow the request, and escalate it to the admin.
[Area("Customer")]
[Authorize(Roles = nameof(UserRole.Customer))]
public class ReturnsController : Controller
{
    private readonly IReturnService _returns;
    private readonly IOrderService _orders;

    public ReturnsController(IReturnService returns, IOrderService orders) { _returns = returns; _orders = orders; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index() =>
        View(await _returns.ListForCustomerAsync(CurrentUserId));

    public async Task<IActionResult> Details(Guid id)
    {
        var request = await _returns.GetAsync(id);
        if (request is null || request.Order.CustomerId != CurrentUserId) return NotFound();
        return View(request);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var model = new ReturnCreateViewModel { Orders = await EligibleOrdersAsync() };
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ReturnCreateViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Reason)) ModelState.AddModelError(nameof(model.Reason), "Choose a reason.");
        if (string.IsNullOrWhiteSpace(model.Description)) ModelState.AddModelError(nameof(model.Description), "Describe the problem.");

        // The form shows the pieces of every order; only the pieces of the chosen order are used.
        var eligible = await EligibleOrdersAsync();
        var selected = eligible.FirstOrDefault(o => o.Id == model.OrderId);
        var allowedItemIds = selected?.Items.Select(i => i.OrderItemId).ToHashSet() ?? new HashSet<Guid>();

        var items = new List<(Guid OrderItemId, int Quantity)>();
        foreach (var key in Request.Form.Keys.Where(k => k.StartsWith("qty_")))
        {
            if (!Guid.TryParse(key[4..], out var itemId) || !allowedItemIds.Contains(itemId)) continue;
            if (int.TryParse(Request.Form[key], out var quantity) && quantity > 0)
                items.Add((itemId, quantity));
        }
        if (items.Count == 0) ModelState.AddModelError(string.Empty, "Choose at least one piece to return.");
        if (model.OrderId == Guid.Empty || selected is null) ModelState.AddModelError(string.Empty, "Choose the order.");

        if (!ModelState.IsValid)
        {
            model.Orders = eligible;
            return View(model);
        }

        var (ok, error) = await _returns.RequestAsync(CurrentUserId, model.OrderId, model.Reason, model.Description, items);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error!);
            model.Orders = eligible;
            return View(model);
        }

        TempData["Success"] = "The return request was sent to the vendor.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Escalate(Guid id)
    {
        var (ok, error) = await _returns.EscalateAsync(id, CurrentUserId);
        TempData[ok ? "Success" : "Error"] = ok ? "The request was escalated to the admin." : error;
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<IReadOnlyList<ReturnOrderOptionViewModel>> EligibleOrdersAsync()
    {
        var orders = await _orders.ListForCustomerAsync(CurrentUserId);
        var openOrderIds = (await _returns.ListForCustomerAsync(CurrentUserId))
            .Where(r => r.Status is ReturnStatus.Pending or ReturnStatus.UnderReview or ReturnStatus.Approved)
            .Select(r => r.OrderId).ToHashSet();

        return orders
            .Where(o => o.OrderStatus is OrderStatus.Delivered or OrderStatus.PartiallyRefunded)
            .Where(o => o.ReturnWindowEndsAt is null || o.ReturnWindowEndsAt > DateTime.UtcNow)
            .Where(o => !openOrderIds.Contains(o.Id))
            .Select(o => new ReturnOrderOptionViewModel
            {
                Id = o.Id,
                OrderNumber = o.OrderNumber,
                VendorName = o.VendorProfile.StoreName,
                DeliveredAt = o.DeliveredAt ?? o.CreatedAt,
                WindowEndsAt = o.ReturnWindowEndsAt,
                Items = o.Items.Select(i => new ReturnItemOptionViewModel
                {
                    OrderItemId = i.Id,
                    Name = i.ProductNameSnapshot,
                    Variant = i.VariantSnapshot,
                    OrderedQuantity = i.Quantity
                }).ToList()
            }).ToList();
    }
}
