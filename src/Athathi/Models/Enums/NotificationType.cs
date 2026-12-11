namespace Athathi.Models.Enums;

/// <summary>What a notification is about. Final values are confirmed per module.</summary>
public enum NotificationType
{
    OrderUpdate,
    NewMessage,
    PaymentUpdate,
    ReturnUpdate,
    VendorVerification,
    ReviewUpdate,
    ComplaintUpdate,
    ReportUpdate,
    PayoutUpdate,
}
