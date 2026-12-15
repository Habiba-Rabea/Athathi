using System.Security.Claims;
using Athathi.Models.ViewModels.Orders;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Controllers;

// The checkout page. It only collects the delivery details: the services build the page, create the orders and open
// the Paymob card page. The cart cookie is read by the service, which re-reads every price and stock from the database.
[Authorize]
public class CheckoutController : Controller
{
    public const string CartCookie = "athathi_cart";
    private const string PaymobIframeTempKey = "PaymobIframeUrl";

    private readonly ICheckoutService _checkout;
    private readonly IPaymentService _payments;

    public CheckoutController(ICheckoutService checkout, IPaymentService payments)
    {
        _checkout = checkout;
        _payments = payments;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index(int? governorateId = null)
    {
        CheckoutViewModel? draft = governorateId.HasValue
            ? new CheckoutViewModel { GovernorateId = governorateId }
            : null;

        return View(await _checkout.BuildPageAsync(CurrentUserId, Request.Cookies[CartCookie], draft));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index([Bind(Prefix = "Form")] CheckoutViewModel model)
    {
        var cartJson = string.IsNullOrWhiteSpace(model.CartJson) ? Request.Cookies[CartCookie] : model.CartJson;

        if (!ModelState.IsValid)
        {
            var errors = string.Join(" | ", ModelState
                .Where(x => x.Value?.Errors.Count > 0)
                .Select(x => $"{x.Key}: {string.Join(", ", x.Value!.Errors.Select(e => e.ErrorMessage))}"));

            TempData["Error"] = $"Validation failed: {errors}";
            return View(await _checkout.BuildPageAsync(CurrentUserId, cartJson, model));
        }

        IReadOnlyList<Guid> orderIds;
        try
        {
            // 1 transaction: orders per vendor + items snapshot + stock held + Payment = Pending.
            orderIds = await _checkout.PlaceOrderAsync(CurrentUserId, model);
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            TempData["Error"] = ex.Message;
            return View(await _checkout.BuildPageAsync(CurrentUserId, cartJson, model));
        }

        try
        {
            // Store the Paymob iframe URL so Payments/Index can render it inside the split-view layout.
            var cardPage = await _payments.StartPaymentAsync(orderIds[0], CurrentUserId);
            if (!string.IsNullOrWhiteSpace(cardPage))
                TempData[PaymobIframeTempKey] = cardPage;
            else
                TempData["Error"] = "Paymob did not return a payment URL. Check ApiKey, HmacSecret, IframeId, and CardIntegrationId.";
        }
        catch (InvalidOperationException ex)
        {
            // The orders exist and the pieces are held for a few minutes: the customer can press "Pay now" again.
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction("Index", "Payments", new { orderId = orderIds[0], placed = 1 });
    }
}
