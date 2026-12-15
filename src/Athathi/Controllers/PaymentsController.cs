using Athathi.Integrations.Payments;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Orders;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Text.Json;

namespace Athathi.Controllers;

[Authorize]
public class PaymentsController : Controller
{
    private const string PaymobIframeTempKey = "PaymobIframeUrl";

    private readonly IPaymentService _payments;
    private readonly IPaymobCardService _paymob;
    private readonly ILogger<PaymentsController> _log;

    public PaymentsController(IPaymentService payments, IPaymobCardService paymob, ILogger<PaymentsController> log)
    {
        _payments = payments;
        _paymob = paymob;
        _log = log;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index(Guid? orderId, bool placed = false, bool returned = false)
    {
        if (orderId is not { } id)
            return RedirectToAction("Index", "Orders", new { area = "Customer" });

        var page = await _payments.GetPayPageAsync(id, CurrentUserId, placed, returned);
        if (page is null) return NotFound();

        if (!returned && page.State == PayPageState.Unpaid
                      && TempData.TryGetValue(PaymobIframeTempKey, out var urlObj)
                      && urlObj is string iframeUrl
                      && !string.IsNullOrWhiteSpace(iframeUrl))
        {
            ViewBag.PaymobIframeUrl = iframeUrl;
            TempData.Keep(PaymobIframeTempKey);
        }
        else
        {
            TempData.Remove(PaymobIframeTempKey);
        }

        return View(page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(Guid orderId)
    {
        try
        {
            var cardPage = await _payments.StartPaymentAsync(orderId, CurrentUserId);
            if (!string.IsNullOrWhiteSpace(cardPage))
                TempData[PaymobIframeTempKey] = cardPage;

            return RedirectToAction(nameof(Index), new { orderId });
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index), new { orderId });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Return([FromQuery(Name = "merchant_order_id")] string? merchantOrderId)
    {
        var orderId = await _payments.FindOrderIdByMerchantOrderAsync(merchantOrderId);
        return orderId is null
            ? RedirectToAction("Index", "Orders", new { area = "Customer" })
            : RedirectToAction(nameof(Index), new { orderId, returned = true });
    }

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
