namespace Athathi.Models.Entities.ReviewsReports;

/// <summary>
/// A photo attached to a review.
/// </summary>
public class ReviewImage
{
    public Guid Id { get; set; }
    public string ImageUrl { get; set; } = string.Empty;

    // Relationships
    public Guid ReviewId { get; set; }
    public Review Review { get; set; } = null!;
}
