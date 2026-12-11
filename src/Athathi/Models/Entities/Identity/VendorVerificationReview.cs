using Athathi.Models.Enums;

namespace Athathi.Models.Entities.Identity;

/// <summary>
/// The result of an admin reviewing a vendor's verification.
/// Answers the question: "what was the review decision?"
/// </summary>
public class VendorVerificationReview
{
    public Guid Id { get; set; }
    public VendorVerificationStatus Decision { get; set; }   // Approved or Rejected
    public string? Notes { get; set; }                       // reason for rejection, or a request for more documents
    public DateTime ReviewedAt { get; set; } = DateTime.UtcNow;

    // The store that was reviewed
    public Guid VendorProfileId { get; set; }
    public VendorProfile VendorProfile { get; set; } = null!;
}
