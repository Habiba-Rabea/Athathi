using System.Security.Claims;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Controllers;

// Any signed-in user can report a product, review or vendor. The admin area handles the decision.
[Authorize]
public class ReportsController : Controller
{
    private readonly IReportService _reports;

    public ReportsController(IReportService reports) => _reports = reports;

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string description, string? relatedEntityType, Guid? relatedEntityId, string? returnUrl)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        try
        {
            await _reports.SubmitAsync(userId, description, relatedEntityType, relatedEntityId);
            TempData["Success"] = "Thank you. Your report was sent to the admin.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);
        return RedirectToAction("Index", "Home");
    }
}
