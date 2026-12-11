namespace Athathi.Models.Enums;

/// <summary>State of a vendor's price offer. Final values are confirmed per module.</summary>
public enum QuoteStatus
{
    Pending,
    Accepted,
    Rejected,
    Expired,
}
