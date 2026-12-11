namespace Athathi.Models.Enums;

/// <summary>State of a refund. Final values are confirmed per module.</summary>
public enum RefundStatus
{
    Pending,
    Processing,
    Completed,
    Failed,
}
