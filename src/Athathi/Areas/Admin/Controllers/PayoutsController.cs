using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Admin.Controllers;

// Approve what the platform owes each vendor and record the transfer reference.
[Area("Admin")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class PayoutsController : Controller
{
    private readonly IPayoutService _payouts;

    public PayoutsController(IPayoutService payouts) => _payouts = payouts;

    public async Task<IActionResult> Index() => View(await _payouts.ListForAdminAsync());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(Guid id)
    {
        try
        {
            await _payouts.ApproveAsync(id, CurrentUserId);
            TempData["Success"] = "The payout was approved.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkPaid(Guid id, string reference)
    {
        try
        {
            await _payouts.MarkPaidAsync(id, CurrentUserId, reference);
            TempData["Success"] = "The payout was marked as paid.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Generate()
    {
        var created = await _payouts.GenerateDueAsync(HttpContext.RequestAborted);
        TempData["Success"] = $"Due payouts created: {created}.";
        return RedirectToAction(nameof(Index));
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
