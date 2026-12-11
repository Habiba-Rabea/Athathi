namespace Athathi.Models.Entities.Returns;

/// <summary>
/// A photo proving the problem with a returned product.
/// </summary>
public class ReturnImage
{
    public Guid Id { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    // Relationships
    public Guid ReturnRequestId { get; set; }
    public ReturnRequest ReturnRequest { get; set; } = null!;
}
