using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Admin.Controllers;

// Read customer complaints and record how they were resolved.
[Area("Admin")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class ComplaintsController : Controller
{
    private readonly IComplaintService _complaints;

    public ComplaintsController(IComplaintService complaints) => _complaints = complaints;

    public async Task<IActionResult> Index(ComplaintStatus? status)
    {
        ViewBag.Status = status;
        return View(await _complaints.ListForAdminAsync(status));
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var complaint = await _complaints.GetAsync(id);
        return complaint is null ? NotFound() : View(complaint);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(Guid id)
    {
        try
        {
            await _complaints.StartAsync(id, CurrentUserId);
            TempData["Success"] = "The complaint is now in progress.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Resolve(Guid id, string notes)
    {
        try
        {
            await _complaints.ResolveAsync(id, CurrentUserId, notes);
            TempData["Success"] = "The complaint was resolved and the customer was notified.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
