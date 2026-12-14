using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Customer.Controllers;

// Read updates about orders, quotes and returns.
[Area("Customer")]
[Authorize(Roles = nameof(UserRole.Customer))]
public class NotificationsController : Controller
{
    private readonly INotificationService _notifications;

    public NotificationsController(INotificationService notifications) => _notifications = notifications;

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index()
    {
        ViewBag.Unread = await _notifications.CountUnreadAsync(CurrentUserId);
        return View(await _notifications.ListAsync(CurrentUserId, 100));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(Guid id)
    {
        await _notifications.MarkReadAsync(id, CurrentUserId);   // the service only lets users mark their own
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead()
    {
        foreach (var notification in await _notifications.ListAsync(CurrentUserId, 200))
            if (!notification.IsRead) await _notifications.MarkReadAsync(notification.Id, CurrentUserId);
        return RedirectToAction(nameof(Index));
    }
}
