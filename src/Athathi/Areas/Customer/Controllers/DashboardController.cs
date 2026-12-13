using System.Security.Claims;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Account;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Areas.Customer.Controllers;

// Shortcuts to recent orders, designs, requests and unread notifications.
[Area("Customer")]
[Authorize(Roles = nameof(UserRole.Customer))]
public class DashboardController : Controller
{
    private readonly IOrderService _orders;
    private readonly INotificationService _notifications;
    private readonly IDesignService _designs;
    private readonly ICustomRequestService _requests;
    private readonly IReturnService _returns;
    private readonly IAccountService _accounts;

    public DashboardController(IOrderService orders, INotificationService notifications, IDesignService designs,
        ICustomRequestService requests, IReturnService returns, IAccountService accounts)
    { _orders = orders; _notifications = notifications; _designs = designs; _requests = requests; _returns = returns; _accounts = accounts; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index()
    {
        var orders = await _orders.ListForCustomerAsync(CurrentUserId);
        var designs = await _designs.ListSavedAsync(CurrentUserId);
        var requests = await _requests.ListForCustomerAsync(CurrentUserId);
        var returns = await _returns.ListForCustomerAsync(CurrentUserId);
        var profile = await _accounts.GetCustomerProfileAsync(CurrentUserId);

        return View(new CustomerDashboardViewModel
        {
            FullName = profile?.FullName,
            OrdersCount = orders.Count,
            RecentOrders = orders.Take(5).ToList(),
            UnreadNotifications = await _notifications.CountUnreadAsync(CurrentUserId),
            RecentNotifications = await _notifications.ListAsync(CurrentUserId, 5),
            SavedDesignsCount = designs.Count,
            RecentDesigns = designs.Take(4).ToList(),
            CustomRequestsCount = requests.Count,
            RecentRequests = requests.Take(3).ToList(),
            OpenReturns = returns.Count(r => r.Status is ReturnStatus.Pending or ReturnStatus.UnderReview)
        });
    }
}
