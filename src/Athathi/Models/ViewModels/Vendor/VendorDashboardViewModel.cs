using Athathi.Models.Enums;

namespace Athathi.Models.ViewModels.Vendor;

// The vendor dashboard: verification state and the latest notifications.
public class VendorDashboardViewModel
{
    public string StoreName { get; set; } = string.Empty;
    public VendorVerificationStatus Status { get; set; }
    public IReadOnlyList<NotificationItemViewModel> Notifications { get; set; } = Array.Empty<NotificationItemViewModel>();
}

public class NotificationItemViewModel
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsRead { get; set; }
}
