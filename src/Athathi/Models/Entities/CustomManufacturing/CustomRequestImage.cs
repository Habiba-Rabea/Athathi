namespace Athathi.Models.Entities.CustomManufacturing;

/// <summary>
/// A reference picture attached to a custom request.
/// </summary>
public class CustomRequestImage
{
    public Guid Id { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    // Relationships
    public Guid CustomRequestId { get; set; }
    public CustomRequest CustomRequest { get; set; } = null!;
}
