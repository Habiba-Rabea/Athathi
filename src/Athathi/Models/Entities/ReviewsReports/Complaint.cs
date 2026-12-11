using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;

namespace Athathi.Models.Entities.ReviewsReports;

/// <summary>
/// A formal complaint a user sends to the admin.
/// </summary>
public class Complaint
{
    public Guid Id { get; set; }
    public string Type { get; set; } = string.Empty;   // Temporary string: the plan has no enum for this yet.
    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ComplaintStatus Status { get; set; } = ComplaintStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? ResolutionNotes { get; set; }
    public DateTime? ResolvedAt { get; set; }

    // Relationships
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public ICollection<ComplaintAttachment> Attachments { get; set; } = new List<ComplaintAttachment>();
}
