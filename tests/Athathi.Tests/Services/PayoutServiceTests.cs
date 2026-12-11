using Athathi.Data;
using Athathi.Models.Entities.Identity;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Entities.Returns;
using Athathi.Models.Enums;
using Athathi.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Athathi.Tests.Services;

public class PayoutServiceTests
{
    [Fact]
    public async Task Payout_uses_the_price_snapshot_and_the_fixed_ten_percent()
    {
        await using var db = TestDb.Create();
        var order = await SeedOrderAsync(db, (1000m, 1), (250m, 2));
        var service = Create(db);

        var payout = await service.TryGenerateAsync(order.Id);

        Assert.NotNull(payout);
        Assert.Equal(1550m, payout!.GrossAmount);
        Assert.Equal(150m, payout.CommissionAmount);
        Assert.Equal(1400m, payout.NetAmount);
        Assert.Equal(10m, payout.CommissionRate);
        Assert.Equal(PayoutStatus.Pending, payout.Status);
    }

    [Fact]
    public async Task A_completed_refund_reduces_the_payout_before_it_is_paid()
    {
        await using var db = TestDb.Create();
        var order = await SeedOrderAsync(db, (1000m, 1), (250m, 2));
        var chairs = await db.OrderItems.SingleAsync(i => i.UnitPrice == 250);
        var service = Create(db);
        var payout = await service.TryGenerateAsync(order.Id);
        Assert.NotNull(payout);

        await AddCompletedRefundAsync(db, order, chairs, 1);
        await service.RecalculateAfterRefundAsync(order.Id);

        var stored = await db.VendorPayouts.SingleAsync();
        Assert.Equal(1300m, stored.GrossAmount);
        Assert.Equal(125m, stored.CommissionAmount);
        Assert.Equal(1175m, stored.NetAmount);
        Assert.Equal(PayoutStatus.Pending, stored.Status);
    }

    [Fact]
    public async Task Returning_every_piece_cancels_the_payout()
    {
        await using var db = TestDb.Create();
        var order = await SeedOrderAsync(db, (1000m, 1), (250m, 2));
        var sofa = await db.OrderItems.SingleAsync(i => i.UnitPrice == 1000);
        var chairs = await db.OrderItems.SingleAsync(i => i.UnitPrice == 250);
        var service = Create(db);
        Assert.NotNull(await service.TryGenerateAsync(order.Id));

        await AddCompletedRefundAsync(db, order, sofa, 1);
        await AddCompletedRefundAsync(db, order, chairs, 2);
        await service.RecalculateAfterRefundAsync(order.Id);

        var stored = await db.VendorPayouts.SingleAsync();
        Assert.Equal(PayoutStatus.Cancelled, stored.Status);
        Assert.Equal(0m, stored.NetAmount);
    }

    [Fact]
    public async Task A_refund_after_payment_does_not_change_the_payout_and_is_recorded()
    {
        await using var db = TestDb.Create();
        var order = await SeedOrderAsync(db, (1000m, 1), (250m, 2));
        var chairs = await db.OrderItems.SingleAsync(i => i.UnitPrice == 250);
        var service = Create(db);
        var payout = await service.TryGenerateAsync(order.Id);
        payout!.Status = PayoutStatus.Paid;
        await db.SaveChangesAsync();

        await AddCompletedRefundAsync(db, order, chairs, 1);
        await service.RecalculateAfterRefundAsync(order.Id);

        var stored = await db.VendorPayouts.SingleAsync();
        Assert.Equal(PayoutStatus.Paid, stored.Status);
        Assert.Equal(1400m, stored.NetAmount);
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "REFUND_AFTER_PAYOUT_PAID"));
    }

    [Fact]
    public async Task No_payout_before_the_return_window_ends()
    {
        await using var db = TestDb.Create();
        var order = await SeedOrderAsync(db, (1000m, 1));
        order.ReturnWindowEndsAt = DateTime.UtcNow.AddDays(3);
        await db.SaveChangesAsync();

        Assert.Null(await Create(db).TryGenerateAsync(order.Id));
    }

    [Fact]
    public async Task An_open_return_request_blocks_the_payout()
    {
        await using var db = TestDb.Create();
        var order = await SeedOrderAsync(db, (1000m, 1));
        db.ReturnRequests.Add(new ReturnRequest
        {
            Id = Guid.NewGuid(), OrderId = order.Id, Reason = "Damaged", Description = "A scratch",
            Status = ReturnStatus.UnderReview
        });
        await db.SaveChangesAsync();

        Assert.Null(await Create(db).TryGenerateAsync(order.Id));
    }

    [Fact]
    public async Task A_payout_is_created_once_and_auto_approved_when_configured()
    {
        await using var db = TestDb.Create();
        var order = await SeedOrderAsync(db, (1000m, 1));
        var service = Create(db, autoApprove: true);

        var first = await service.TryGenerateAsync(order.Id);
        var second = await service.TryGenerateAsync(order.Id);

        Assert.NotNull(first);
        Assert.Null(second);
        Assert.Equal(PayoutStatus.Approved, first!.Status);
        Assert.Equal(1, await db.VendorPayouts.CountAsync());
    }

    private static PayoutService Create(ApplicationDbContext db, bool autoApprove = false)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Commission:DefaultRatePercent"] = "10",
            ["Payouts:AutoApprove"] = autoApprove.ToString()
        }).Build();
        return new PayoutService(db, new FakeNotifications(), new AuditLogService(db), config);
    }

    private static async Task<Order> SeedOrderAsync(ApplicationDbContext db, params (decimal Price, int Quantity)[] lines)
    {
        var vendor = new VendorProfile
        {
            Id = Guid.NewGuid(), StoreName = "Wood", UserId = Guid.NewGuid()
        };
        db.VendorProfiles.Add(vendor);

        var order = new Order
        {
            Id = Guid.NewGuid(), OrderNumber = "ATH-PAY-" + vendor.Id.ToString("N")[..6],
            CustomerId = Guid.NewGuid(), VendorProfileId = vendor.Id,
            OrderStatus = OrderStatus.Delivered, ShippingCost = 50,
            DeliveredAt = DateTime.UtcNow.AddDays(-20),
            DeliveryConfirmedAt = DateTime.UtcNow.AddDays(-20),
            ReturnWindowEndsAt = DateTime.UtcNow.AddDays(-1)
        };
        db.Orders.Add(order);

        foreach (var (price, quantity) in lines)
            db.OrderItems.Add(new OrderItem
            {
                Id = Guid.NewGuid(), OrderId = order.Id, UnitPrice = price, Quantity = quantity,
                ProductNameSnapshot = $"Item {price}"
            });

        await db.SaveChangesAsync();
        return order;
    }

    private static async Task AddCompletedRefundAsync(ApplicationDbContext db, Order order, OrderItem item, int quantity)
    {
        var request = new ReturnRequest
        {
            Id = Guid.NewGuid(), OrderId = order.Id, Reason = "Damaged", Description = "A scratch",
            Status = ReturnStatus.Closed, ClosedAt = DateTime.UtcNow
        };
        request.Items.Add(new ReturnItem { Id = Guid.NewGuid(), OrderItemId = item.Id, Quantity = quantity });
        request.Refunds.Add(new Refund
        {
            Id = Guid.NewGuid(), Amount = quantity * item.UnitPrice, RefundStatus = RefundStatus.Completed,
            Reason = "Returned", ProcessedAt = DateTime.UtcNow
        });
        db.ReturnRequests.Add(request);
        await db.SaveChangesAsync();
    }
}
