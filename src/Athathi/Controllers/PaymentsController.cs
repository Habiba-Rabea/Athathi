using System.Security.Claims;
using System.Text.Json;
using Athathi.Integrations.Payments;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Controllers;

// Card payment pages + the endpoints Paymob calls. All the rules live in IPaymentService; Paymob itself
// is only reached through IPaymobCardService.
[Authorize]
public class PaymentsController : Controller
{
    private readonly IPaymentService _payments;
    private readonly IPaymobCardService _paymob;
    private readonly ILogger<PaymentsController> _log;

    public PaymentsController(IPaymentService payments, IPaymobCardService paymob, ILogger<PaymentsController> log)
    { _payments = payments; _paymob = paymob; _log = log; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // The payment page: pending (pay now), paid, or cancelled. It always shows what the DATABASE says.
    public async Task<IActionResult> Index(Guid? orderId, bool placed = false, bool returned = false)
    {
        if (orderId is not { } id) return RedirectToAction("Index", "Orders", new { area = "Customer" });
        var page = await _payments.GetPayPageAsync(id, CurrentUserId, placed, returned);
        return page is null ? NotFound() : View(page);
    }

    // Opens (or re-opens) the Paymob card page for the whole checkout.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(Guid orderId)
    {
        try
        {
            var cardPage = await _payments.StartPaymentAsync(orderId, CurrentUserId);
            return cardPage is null ? RedirectToAction(nameof(Index), new { orderId }) : Redirect(cardPage);
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index), new { orderId });
        }
    }

    // Paymob sends the customer back here (the "transaction response callback" set in the Paymob dashboard).
    // The query string is NOT trusted: we only find the order and show the real status from the database.
    [HttpGet]
    public async Task<IActionResult> Return([FromQuery(Name = "merchant_order_id")] string? merchantOrderId)
    {
        var orderId = await _payments.FindOrderIdByMerchantOrderAsync(merchantOrderId);
        return orderId is null
            ? RedirectToAction("Index", "Orders", new { area = "Customer" })
            : RedirectToAction(nameof(Index), new { orderId, returned = true });
    }

    // Development only: no Paymob keys, so the payment can be simulated. Unavailable otherwise.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Simulate(Guid orderId)
    {
        try
        {
            await _payments.SimulateSuccessAsync(orderId, CurrentUserId);
            TempData["Success"] = "The payment was marked as successful (development simulation).";
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
        return RedirectToAction(nameof(Index), new { orderId });
    }

    // Paymob's server-to-server notification: no sign-in, no antiforgery, authenticated by the HMAC.
    //   200 = received (processed, duplicate, ignored or unknown: Paymob must not retry)
    //   401 = bad signature,  500 = a temporary problem on our side: Paymob will retry.
    [HttpPost, AllowAnonymous, IgnoreAntiforgeryToken]
    [RequestSizeLimit(256 * 1024)]
    public async Task<IActionResult> Webhook()
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync();

        PaymobEvent? evt;
        try
        {
            using var document = JsonDocument.Parse(body);
            evt = _paymob.VerifyCallback(document.RootElement.Clone(), Request.Query["hmac"].FirstOrDefault());
        }
        catch (JsonException)
        {
            return BadRequest();
        }

        if (evt is null)
        {
            _log.LogWarning("Paymob webhook rejected: missing or invalid HMAC.");
            return Unauthorized();
        }

        try
        {
            var result = await _payments.HandleCallbackAsync(evt);
            _log.LogInformation("Paymob webhook {Event} -> {Result}", evt.EventId, result);
            return Ok();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Paymob webhook {Event} failed; Paymob will retry.", evt.EventId);
            return StatusCode(StatusCodes.Status500InternalServerError);
        }
    }
}
