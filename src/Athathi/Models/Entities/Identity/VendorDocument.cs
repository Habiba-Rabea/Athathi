using Athathi.Models.Enums;

namespace Athathi.Models.Entities.Identity;

/// <summary>
/// A file a vendor uploaded to prove identity or business activity.
/// Answers the question: "what did the vendor upload?"
/// </summary>
public class VendorDocument
{
    public Guid Id { get; set; }

    // Temporarily a string because DocumentType is not in the plan's list of enums.
    // If the team adds an enum for it, change the type here and in the configuration.
    public string DocumentType { get; set; } = string.Empty;

    public string FileUrl { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public DocumentStatus Status { get; set; } = DocumentStatus.Pending;
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    // The store that owns this document
    public Guid VendorProfileId { get; set; }
    public VendorProfile VendorProfile { get; set; } = null!;
}
