using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Admin.Controllers;

// Review user reports about products, reviews or vendors.
[Area("Admin")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class ReportsController : Controller
{
    private readonly IReportService _reports;

    public ReportsController(IReportService reports) => _reports = reports;

    public async Task<IActionResult> Index(ReportStatus? status)
    {
        ViewBag.Status = status;
        return View(await _reports.ListForAdminAsync(status));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(Guid id, ReportStatus status, string? notes)
    {
        try
        {
            await _reports.UpdateStatusAsync(id, CurrentUserId, status, notes);
            TempData["Success"] = "The report was updated and the reporter was notified.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
