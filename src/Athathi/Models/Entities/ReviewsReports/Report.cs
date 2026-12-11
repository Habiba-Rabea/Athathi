using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;

namespace Athathi.Models.Entities.ReviewsReports;

/// <summary>
/// A user report about content or behaviour that breaks the rules.
/// </summary>
public class Report
{
    public Guid Id { get; set; }
    public string Description { get; set; } = string.Empty;
    public ReportStatus Status { get; set; } = ReportStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? ResolutionNotes { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string? RelatedEntityType { get; set; }   // What was reported: Product, Review or Vendor
    public Guid? RelatedEntityId { get; set; }

    // Relationships
    public Guid ReporterId { get; set; }
    public ApplicationUser Reporter { get; set; } = null!;
}
