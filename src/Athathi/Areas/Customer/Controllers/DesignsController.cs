using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Customer.Controllers;

// The saved AI color previews of the customer.
[Area("Customer")]
[Authorize(Roles = nameof(UserRole.Customer))]
public class DesignsController : Controller
{
    private readonly IDesignService _designs;

    public DesignsController(IDesignService designs) => _designs = designs;

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index() =>
        View(await _designs.ListSavedAsync(CurrentUserId));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        var removed = await _designs.DeleteSavedAsync(CurrentUserId, id);
        TempData[removed ? "Success" : "Error"] =
            removed ? "The saved design was removed." : "The saved design could not be removed.";
        return RedirectToAction(nameof(Index));
    }
}
