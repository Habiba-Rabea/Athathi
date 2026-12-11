namespace Athathi.Models.Entities.ReviewsReports;

/// <summary>
/// A file attached to a complaint.
/// </summary>
public class ComplaintAttachment
{
    public Guid Id { get; set; }
    public string FileUrl { get; set; } = string.Empty;
    public string FileType { get; set; } = string.Empty;
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    // Relationships
    public Guid ComplaintId { get; set; }
    public Complaint Complaint { get; set; } = null!;
}
