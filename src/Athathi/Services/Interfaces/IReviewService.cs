using Athathi.Models.Entities.ReviewsReports;
using Athathi.Models.Enums;

namespace Athathi.Services.Interfaces;

// Customer reviews (only for products they bought) and their moderation.
public interface IReviewService
{
    // True only when the customer bought the product, received it, and has not reviewed it yet.
    Task<bool> CanReviewAsync(Guid userId, Guid productId);

    Task<Guid> CreateAsync(Guid userId, Guid productId, byte rating, string? comment,
        IReadOnlyList<string>? imageUrls = null);

    Task<Review?> GetAsync(Guid id);
    Task<IReadOnlyList<Review>> ListForCustomerAsync(Guid userId);
    Task<IReadOnlyList<Review>> ListForAdminAsync(ReviewStatus? status);

    // Admin decision: Approved reviews appear on the product page and count in its rating.
    Task ModerateAsync(Guid reviewId, Guid adminUserId, ReviewStatus status, string? note);

    // Recomputes Product.AverageRating / ReviewCount and the vendor's average from approved reviews.
    Task RecalculateProductRatingAsync(Guid productId);
}
