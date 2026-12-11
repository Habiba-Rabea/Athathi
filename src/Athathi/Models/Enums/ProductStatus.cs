namespace Athathi.Models.Enums;

/// <summary>Where a product is in the approval flow. Final values are confirmed per module.</summary>
public enum ProductStatus
{
    Draft,
    PendingApproval,
    Published,
    Rejected,
}
