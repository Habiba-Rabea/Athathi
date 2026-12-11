using Athathi.Data;
using Athathi.Models.Entities.ReviewsReports;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

// Customer reviews (only for products they bought) and their moderation.
public class ReviewService : IReviewService
{
    private readonly ApplicationDbContext _db;
    private readonly INotificationService _notifications;
    private readonly IAuditLogService _audit;

    public ReviewService(ApplicationDbContext db, INotificationService notifications, IAuditLogService audit)
    { _db = db; _notifications = notifications; _audit = audit; }

    private IQueryable<Review> BaseQuery() =>
        _db.Reviews
            .Include(r => r.User)
            .Include(r => r.Images)
            .Include(r => r.Product)
            .ThenInclude(p => p.VendorProfile);

    public async Task<bool> CanReviewAsync(Guid userId, Guid productId)
    {
        var bought = await _db.Orders.AsNoTracking().AnyAsync(o =>
            o.CustomerId == userId &&
            (o.OrderStatus == OrderStatus.Delivered || o.OrderStatus == OrderStatus.PartiallyRefunded) &&
            o.Items.Any(i => i.ProductVariantId != null && i.ProductVariant!.ProductId == productId));

        if (!bought) return false;

        return !await _db.Reviews.AsNoTracking()
            .AnyAsync(r => r.UserId == userId && r.ProductId == productId);
    }

    public async Task<Guid> CreateAsync(Guid userId, Guid productId, byte rating, string? comment,
        IReadOnlyList<string>? imageUrls = null)
    {
        if (rating is < 1 or > 5)
            throw new InvalidOperationException("The rating must be between 1 and 5.");

        if (comment?.Length > 2000)
            throw new InvalidOperationException("The review text is too long.");

        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId);
        if (product is null)
            throw new InvalidOperationException("The product was not found.");

        if (!await CanReviewAsync(userId, productId))
            throw new InvalidOperationException("You can review the product only once and only after receiving it.");

        var review = new Review
        {
            UserId = userId,
            ProductId = productId,
            Rating = rating,
            Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
            Status = ReviewStatus.Pending
        };

        foreach (var url in imageUrls ?? Array.Empty<string>())
            if (!string.IsNullOrWhiteSpace(url))
                review.Images.Add(new ReviewImage { ImageUrl = url });

        _db.Reviews.Add(review);
        await _db.SaveChangesAsync();

        await _audit.LogAsync(userId, "ReviewSubmitted", nameof(Review), review.Id, $"Rating {rating}");
        return review.Id;
    }

    public Task<Review?> GetAsync(Guid id) =>
        BaseQuery().FirstOrDefaultAsync(r => r.Id == id);

    public async Task<IReadOnlyList<Review>> ListForCustomerAsync(Guid userId) =>
        await BaseQuery().Where(r => r.UserId == userId).OrderByDescending(r => r.CreatedAt).ToListAsync();

    public async Task<IReadOnlyList<Review>> ListForAdminAsync(ReviewStatus? status)
    {
        var query = BaseQuery();
        if (status is not null) query = query.Where(r => r.Status == status);
        return await query.OrderBy(r => r.Status == ReviewStatus.Pending ? 0 : 1)
                          .ThenByDescending(r => r.CreatedAt)
                          .ToListAsync();
    }

    public async Task ModerateAsync(Guid reviewId, Guid adminUserId, ReviewStatus status, string? note)
    {
        if (status is not (ReviewStatus.Approved or ReviewStatus.Rejected))
            throw new InvalidOperationException("The review can only be approved or rejected.");

        var review = await _db.Reviews.FirstOrDefaultAsync(r => r.Id == reviewId)
            ?? throw new InvalidOperationException("The review was not found.");

        review.Status = status;
        review.ModerationNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        await _db.SaveChangesAsync();

        await RecalculateProductRatingAsync(review.ProductId);

        await _notifications.NotifyAsync(
            review.UserId, NotificationType.ReviewUpdate,
            status == ReviewStatus.Approved ? "Your review was published" : "Your review was rejected",
            status == ReviewStatus.Approved
                ? "Your review now appears on the product page."
                : $"Your review was rejected. {review.ModerationNote}".Trim(),
            nameof(Review), review.Id);

        await _audit.LogAsync(adminUserId, $"Review{status}", nameof(Review), review.Id, review.ModerationNote);
    }

    public async Task RecalculateProductRatingAsync(Guid productId)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId);
        if (product is null) return;

        var approved = _db.Reviews.Where(r => r.ProductId == productId && r.Status == ReviewStatus.Approved);
        var count = await approved.CountAsync();
        product.ReviewCount = count;
        product.AverageRating = count == 0 ? 0 : Math.Round(await approved.AverageAsync(r => (decimal)r.Rating), 2);

        // The vendor's rating is the flat average of the approved reviews on all their products.
        var vendorId = product.VendorProfileId;
        var vendor = await _db.VendorProfiles.FirstOrDefaultAsync(v => v.Id == vendorId);
        if (vendor is not null)
        {
            var vendorReviews = _db.Reviews.Where(r =>
                r.Status == ReviewStatus.Approved && r.Product.VendorProfileId == vendorId);
            var vendorCount = await vendorReviews.CountAsync();
            vendor.AverageRating = vendorCount == 0
                ? 0
                : Math.Round(await vendorReviews.AverageAsync(r => (decimal)r.Rating), 2);
        }

        await _db.SaveChangesAsync();
    }
}
