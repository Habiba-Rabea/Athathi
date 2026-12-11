namespace Athathi.Models.Enums;

/// <summary>Where a vendor payout stands: waiting for approval, approved, transferred, or cancelled by a full return.</summary>
public enum PayoutStatus
{
    Pending,
    Approved,
    Paid,
    Cancelled,
}
