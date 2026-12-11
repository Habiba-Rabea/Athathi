namespace Athathi.Models.Enums;

/// <summary>State of a return request. Final values are confirmed per module.</summary>
public enum ReturnStatus
{
    Pending,
    UnderReview,
    Approved,
    Rejected,
    Closed,
}
