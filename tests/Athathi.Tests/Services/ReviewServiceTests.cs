using Athathi.Models.Enums;
using Athathi.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Athathi.Tests.Services;

public class ReviewServiceTests
{
    [Fact]
    public async Task Create_fails_when_the_customer_did_not_buy_the_product()
    {
        await using var db = TestDb.Create();
        var (product, _, _) = TestDb.SeedPurchasedProduct(db, Guid.NewGuid());
        var service = new ReviewService(db, new FakeNotifications(), new AuditLogService(db));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateAsync(Guid.NewGuid(), product.Id, 5, "Nice"));
    }

    [Fact]
    public async Task Create_fails_when_the_customer_already_reviewed_the_product()
    {
        await using var db = TestDb.Create();
        var customerId = Guid.NewGuid();
        var (product, _, _) = TestDb.SeedPurchasedProduct(db, customerId);
        var service = new ReviewService(db, new FakeNotifications(), new AuditLogService(db));

        await service.CreateAsync(customerId, product.Id, 4, "Good");
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateAsync(customerId, product.Id, 5, "Again"));

        Assert.False(await service.CanReviewAsync(customerId, product.Id));
    }

    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)6)]
    public async Task Create_rejects_a_rating_outside_one_to_five(byte rating)
    {
        await using var db = TestDb.Create();
        var customerId = Guid.NewGuid();
        var (product, _, _) = TestDb.SeedPurchasedProduct(db, customerId);
        var service = new ReviewService(db, new FakeNotifications(), new AuditLogService(db));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateAsync(customerId, product.Id, rating, "Hmm"));
    }

    [Fact]
    public async Task Only_approved_reviews_count_in_the_rating()
    {
        await using var db = TestDb.Create();
        var customerId = Guid.NewGuid();
        var (product, _, _) = TestDb.SeedPurchasedProduct(db, customerId);
        var notifications = new FakeNotifications();
        var service = new ReviewService(db, notifications, new AuditLogService(db));

        var reviewId = await service.CreateAsync(customerId, product.Id, 4, "Good");

        var afterCreate = await db.Products.FirstAsync(p => p.Id == product.Id);
        Assert.Equal(0, afterCreate.ReviewCount);

        await service.ModerateAsync(reviewId, Guid.NewGuid(), ReviewStatus.Approved, null);

        var afterModeration = await db.Products.FirstAsync(p => p.Id == product.Id);
        Assert.Equal(1, afterModeration.ReviewCount);
        Assert.Equal(4m, afterModeration.AverageRating);
        Assert.Contains(notifications.Sent, n => n.Type == NotificationType.ReviewUpdate);
    }
}
