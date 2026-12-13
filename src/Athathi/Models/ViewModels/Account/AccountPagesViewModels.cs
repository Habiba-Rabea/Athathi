using Athathi.Models.Entities.AI;
using Athathi.Models.Entities.CustomManufacturing;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Entities.System;

namespace Athathi.Models.ViewModels.Account;

// Customer > Profile: the editable fields plus the picture.
public class CustomerProfileViewModel
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? AvatarUrl { get; set; }
}

// Customer > My account: the short version of everything the customer has.
public class CustomerDashboardViewModel
{
    public string? FullName { get; set; }
    public int OrdersCount { get; set; }
    public IReadOnlyList<Order> RecentOrders { get; set; } = Array.Empty<Order>();
    public int UnreadNotifications { get; set; }
    public IReadOnlyList<Notification> RecentNotifications { get; set; } = Array.Empty<Notification>();
    public int SavedDesignsCount { get; set; }
    public IReadOnlyList<SavedDesign> RecentDesigns { get; set; } = Array.Empty<SavedDesign>();
    public int CustomRequestsCount { get; set; }
    public IReadOnlyList<CustomRequest> RecentRequests { get; set; } = Array.Empty<CustomRequest>();
    public int OpenReturns { get; set; }
}

// Admin > Users: the search box and the matching accounts.
public class AdminUserListViewModel
{
    public string? Search { get; set; }
    public IReadOnlyList<AdminUserItemViewModel> Items { get; set; } = Array.Empty<AdminUserItemViewModel>();
}

public class AdminUserItemViewModel
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string Roles { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
}
