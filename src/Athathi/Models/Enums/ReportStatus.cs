namespace Athathi.Models.Enums;

/// <summary>State of a user report. Final values are confirmed per module.</summary>
public enum ReportStatus
{
    Pending,
    UnderReview,
    Resolved,
    Rejected,
}
