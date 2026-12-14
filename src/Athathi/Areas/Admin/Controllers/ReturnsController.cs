using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Admin.Controllers;

// Decide the return requests that were escalated, and close the finished ones.
[Area("Admin")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class ReturnsController : Controller
{
    private readonly IReturnService _returns;

    public ReturnsController(IReturnService returns) => _returns = returns;

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index() =>
        View(await _returns.ListForAdminAsync());

    public async Task<IActionResult> Details(Guid id)
    {
        var request = await _returns.GetAsync(id);
        return request is null ? NotFound() : View(request);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Decide(Guid id, string decision, ReturnResolution? resolution)
    {
        var (ok, error) = await _returns.AdminDecideAsync(id, CurrentUserId, decision, resolution);
        TempData[ok ? "Success" : "Error"] = ok ? "The decision was saved and the customer was told." : error;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(Guid id)
    {
        var (ok, error) = await _returns.CloseAsync(id);
        TempData[ok ? "Success" : "Error"] = ok ? "The request was closed." : error;
        return RedirectToAction(nameof(Details), new { id });
    }
}
