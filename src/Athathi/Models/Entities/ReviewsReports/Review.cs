using Athathi.Models.Entities.Catalog;
using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;

namespace Athathi.Models.Entities.ReviewsReports;

/// <summary>
/// A customer's rating and comment about a product.
/// </summary>
public class Review
{
    public Guid Id { get; set; }
    public byte Rating { get; set; }   // 1 to 5
    public string? Comment { get; set; }
    public ReviewStatus Status { get; set; } = ReviewStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? ModerationNote { get; set; }

    // Relationships
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public ICollection<ReviewImage> Images { get; set; } = new List<ReviewImage>();
}
