using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Vendor;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace Athathi.Areas.Vendor.Controllers;

// Vendor > Dashboard: where the store stands in verification, plus the latest notifications.
// (Sales and order numbers are added with the order module.)
[Area("Vendor")]
[Authorize(Roles = nameof(UserRole.Vendor))]
public class DashboardController : Controller
{
    private readonly IVendorService _vendors;
    private readonly INotificationService _notifications;
    public DashboardController(IVendorService vendors, INotificationService notifications) { _vendors = vendors; _notifications = notifications; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index()
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();

        var latest = await _notifications.ListAsync(CurrentUserId, 5);
        return View(new VendorDashboardViewModel
        {
            StoreName = vendor.StoreName,
            Status = vendor.VerificationStatus,
            Notifications = latest.Select(n => new NotificationItemViewModel
            {
                Id = n.Id, Title = n.Title, Message = n.Message, CreatedAt = n.CreatedAt, IsRead = n.IsRead
            }).ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(Guid id)
    {
        await _notifications.MarkReadAsync(id, CurrentUserId);   // the service only lets users mark their own
        return RedirectToAction(nameof(Index));
    }
}
