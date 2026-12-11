using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Admin.Controllers;

// Moderate customer reviews before they appear on products.
[Area("Admin")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class ReviewsController : Controller
{
    private readonly IReviewService _reviews;

    public ReviewsController(IReviewService reviews) => _reviews = reviews;

    public async Task<IActionResult> Index(ReviewStatus? status)
    {
        ViewBag.Status = status;
        return View(await _reviews.ListForAdminAsync(status));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Moderate(Guid id, ReviewStatus status, string? note)
    {
        try
        {
            await _reviews.ModerateAsync(id, CurrentUserId, status, note);
            TempData["Success"] = status == ReviewStatus.Approved ? "The review was approved." : "The review was rejected.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
