namespace Athathi.Models.Entities.Communication;

/// <summary>
/// A file sent with a message.
/// </summary>
public class MessageAttachment
{
    public Guid Id { get; set; }
    public string FileUrl { get; set; } = string.Empty;
    public string FileType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    // Relationships
    public Guid MessageId { get; set; }
    public Message Message { get; set; } = null!;
}
