using Athathi.Models.Enums;

namespace Athathi.Models.ViewModels.Vendor;

// Admin > Vendors: the list, filtered by verification status.
public class VendorListViewModel
{
    public VendorVerificationStatus? Filter { get; set; }   // null = all
    public IReadOnlyList<VendorListItemViewModel> Items { get; set; } = Array.Empty<VendorListItemViewModel>();
}

public class VendorListItemViewModel
{
    public Guid Id { get; set; }
    public string StoreName { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string OwnerEmail { get; set; } = string.Empty;
    public VendorVerificationStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public int DocumentCount { get; set; }
}

// Admin > Vendors > Details: everything needed to decide, plus the history of earlier decisions.
public class VendorReviewDetailsViewModel
{
    public Guid Id { get; set; }
    public string StoreName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string OwnerEmail { get; set; } = string.Empty;
    public decimal CommissionRate { get; set; }
    public VendorVerificationStatus Status { get; set; }
    public IReadOnlyList<VendorDocumentItemViewModel> Documents { get; set; } = Array.Empty<VendorDocumentItemViewModel>();
    public IReadOnlyList<VendorReviewHistoryItemViewModel> Reviews { get; set; } = Array.Empty<VendorReviewHistoryItemViewModel>();
}

public class VendorReviewHistoryItemViewModel
{
    public VendorVerificationStatus Decision { get; set; }
    public string? Notes { get; set; }
    public DateTime ReviewedAt { get; set; }
}
