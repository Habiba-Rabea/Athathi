using Athathi.Models.Enums;

namespace Athathi.Models.Entities.Identity;

/// <summary>
/// A vendor's store: its public details, verification state and the commission the platform takes.
/// One-to-one with ApplicationUser.
/// </summary>
public class VendorProfile
{
    public Guid Id { get; set; }
    public string StoreName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string? LogoUrl { get; set; }
    public VendorVerificationStatus VerificationStatus { get; set; } = VendorVerificationStatus.Pending;
    public decimal CommissionRate { get; set; }   // percentage taken by the platform
    public decimal AverageRating { get; set; }    // derived: calculated from customer reviews
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // The account this store belongs to
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    // Verification documents and the admin's review results
    public ICollection<VendorDocument> Documents { get; set; } = new List<VendorDocument>();
    public ICollection<VendorVerificationReview> VerificationReviews { get; set; } = new List<VendorVerificationReview>();
}
