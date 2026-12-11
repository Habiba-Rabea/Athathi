using Athathi.Data;
using Athathi.Integrations.Payments;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Enums;
using Athathi.Services.Implementations;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Athathi.Tests.Services;

public class PaymentServiceTests
{
    private sealed class Setup
    {
        public ApplicationDbContext Db = TestDb.Create();
        public FakePaymob Paymob = new();
        public FakeRefunds Refunds = new();
        public FakeNotifications Notifications = new();
        public Order Order = null!;
        public Payment Payment = null!;
        public StockReservation Hold = null!;
        public Guid VariantId;
    }

    // An unpaid order: 1 piece held (stock 5 -> 4), payment pending. 4500 + 50 shipping.
    private static async Task<(Setup S, PaymentService Service)> ArrangeAsync(bool holdActive = true)
    {
        var s = new Setup();
        var (_, variant, order) = TestDb.SeedPurchasedProduct(s.Db, Guid.NewGuid());
        order.OrderStatus = OrderStatus.Pending;
        order.CheckoutGroupId = Guid.NewGuid();
        variant.StockQuantity = holdActive ? 4 : 5;

        var payment = new Payment
        {
            Id = Guid.NewGuid(), OrderId = order.Id, Amount = 4550, Currency = "EGP", PaymentMethod = PaymentMethod.Card,
            PaymentStatus = PaymentStatus.Pending, IdempotencyKey = "k-" + Guid.NewGuid().ToString("N"), GatewayReference = "777"
        };
        var hold = new StockReservation
        {
            Id = Guid.NewGuid(), OrderId = order.Id, ProductVariantId = variant.Id, Quantity = 1, ReservedAt = DateTime.UtcNow,
            Status = holdActive ? StockReservationStatus.Active : StockReservationStatus.Released,
            ReleasedAt = holdActive ? null : DateTime.UtcNow
        };
        s.Db.Payments.Add(payment);
        s.Db.StockReservations.Add(hold);
        await s.Db.SaveChangesAsync();

        s.Order = order; s.Payment = payment; s.Hold = hold; s.VariantId = variant.Id;
        return (s, Build(s));
    }

    private static PaymentService Build(Setup s) => new(
        s.Db, s.Paymob, new StockService(s.Db), s.Refunds, s.Notifications, new AuditLogService(s.Db),
        Options.Create(new PaymobCardOptions { CardIntegrationId = "456", IframeId = "1", ApiKey = "k", HmacSecret = "h" }),
        new TestHostEnvironment(), NullLogger<PaymentService>.Instance);

    private static PaymobEvent Succeeded(Setup s, long cents = 455000, string txn = "9001") => new(
        $"payment.succeeded:{txn}", "payment.succeeded", $"{s.Order.CheckoutGroupId:N}-ab12cd", txn,
        cents, "EGP", null, "777", "456");

    private static PaymobEvent Failed(Setup s, string txn = "9002") => new(
        $"payment.failed:{txn}", "payment.failed", $"{s.Order.CheckoutGroupId:N}-ab12cd", txn,
        455000, "EGP", null, "777", "456", "Insufficient funds");

    [Fact]
    public async Task Successful_payment_confirms_the_order_and_the_stock_hold()
    {
        var (s, service) = await ArrangeAsync();

        var result = await service.HandleCallbackAsync(Succeeded(s));

        Assert.Equal(PaymentCallbackResult.Processed, result);
        var order = await s.Db.Orders.Include(o => o.Payment).Include(o => o.StatusHistory).Include(o => o.StockReservations)
            .FirstAsync(o => o.Id == s.Order.Id);
        Assert.Equal(OrderStatus.Confirmed, order.OrderStatus);
        Assert.Equal(PaymentStatus.Successful, order.Payment!.PaymentStatus);
        Assert.Equal("9001", order.Payment.GatewayTransactionId);
        Assert.NotNull(order.PaidAt);
        Assert.All(order.StockReservations, r => Assert.Equal(StockReservationStatus.Confirmed, r.Status));
        Assert.Contains(order.StatusHistory, h => h.NewStatus == OrderStatus.Confirmed);
        Assert.Equal(4, (await s.Db.ProductVariants.FirstAsync(v => v.Id == s.VariantId)).StockQuantity);   // the piece stays sold
        Assert.Contains(s.Notifications.Sent, n => n.UserId == order.CustomerId);
    }

    [Fact]
    public async Task The_same_event_twice_changes_nothing_the_second_time()
    {
        var (s, service) = await ArrangeAsync();
        await service.HandleCallbackAsync(Succeeded(s));

        var again = await service.HandleCallbackAsync(Succeeded(s));

        Assert.Equal(PaymentCallbackResult.Duplicate, again);
        Assert.Equal(1, await s.Db.PaymentWebhookEvents.CountAsync());
        Assert.Equal(1, await s.Db.OrderStatusHistories.CountAsync(h => h.OrderId == s.Order.Id && h.NewStatus == OrderStatus.Confirmed));
        Assert.Empty(s.Refunds.Extra);
    }

    [Fact]
    public async Task Failed_payment_cancels_the_order_and_returns_the_quantity()
    {
        var (s, service) = await ArrangeAsync();

        await service.HandleCallbackAsync(Failed(s));

        var order = await s.Db.Orders.Include(o => o.Payment).Include(o => o.StockReservations).FirstAsync(o => o.Id == s.Order.Id);
        Assert.Equal(OrderStatus.Cancelled, order.OrderStatus);
        Assert.Equal(PaymentStatus.Failed, order.Payment!.PaymentStatus);
        Assert.Equal("Insufficient funds", order.Payment.FailureReason);
        Assert.All(order.StockReservations, r => Assert.Equal(StockReservationStatus.Released, r.Status));
        Assert.Equal(5, (await s.Db.ProductVariants.FirstAsync(v => v.Id == s.VariantId)).StockQuantity);
    }

    [Fact]
    public async Task A_payment_for_the_wrong_amount_is_not_applied()
    {
        var (s, service) = await ArrangeAsync();

        await service.HandleCallbackAsync(Succeeded(s, cents: 100));

        var order = await s.Db.Orders.Include(o => o.Payment).FirstAsync(o => o.Id == s.Order.Id);
        Assert.Equal(OrderStatus.Pending, order.OrderStatus);
        Assert.Equal(PaymentStatus.Pending, order.Payment!.PaymentStatus);
        Assert.Equal("Failed", (await s.Db.PaymentWebhookEvents.FirstAsync()).ProcessingStatus);
    }

    [Fact]
    public async Task A_callback_from_another_integration_is_rejected()
    {
        var (s, service) = await ArrangeAsync();
        var wallet = Succeeded(s) with { IntegrationId = "999" };

        Assert.Equal(PaymentCallbackResult.Rejected, await service.HandleCallbackAsync(wallet));
        Assert.Equal(PaymentStatus.Pending, (await s.Db.Payments.FirstAsync()).PaymentStatus);
    }

    [Fact]
    public async Task Late_payment_with_stock_available_revives_the_order()
    {
        var (s, service) = await ArrangeAsync(holdActive: false);   // hold already released, stock 5
        var order = await s.Db.Orders.FirstAsync(o => o.Id == s.Order.Id);
        order.OrderStatus = OrderStatus.Cancelled;
        await s.Db.SaveChangesAsync();

        await service.HandleCallbackAsync(Succeeded(s));

        var revived = await s.Db.Orders.Include(o => o.StockReservations).FirstAsync(o => o.Id == s.Order.Id);
        Assert.Equal(OrderStatus.Confirmed, revived.OrderStatus);
        Assert.All(revived.StockReservations, r => Assert.Equal(StockReservationStatus.Confirmed, r.Status));
        Assert.Equal(4, (await s.Db.ProductVariants.FirstAsync(v => v.Id == s.VariantId)).StockQuantity);
        Assert.Empty(s.Refunds.Extra);
    }

    [Fact]
    public async Task Late_payment_without_stock_is_refunded_and_the_order_stays_cancelled()
    {
        var (s, service) = await ArrangeAsync(holdActive: false);
        var order = await s.Db.Orders.FirstAsync(o => o.Id == s.Order.Id);
        order.OrderStatus = OrderStatus.Cancelled;
        (await s.Db.ProductVariants.FirstAsync(v => v.Id == s.VariantId)).StockQuantity = 0;   // somebody else bought it
        await s.Db.SaveChangesAsync();

        await service.HandleCallbackAsync(Succeeded(s));

        Assert.Equal(OrderStatus.Cancelled, (await s.Db.Orders.FirstAsync(o => o.Id == s.Order.Id)).OrderStatus);
        var refund = Assert.Single(s.Refunds.Extra);
        Assert.Equal(4550m, refund.Amount);
        Assert.Equal("9001", refund.Transaction);
    }

    [Fact]
    public async Task A_second_charge_for_a_paid_order_is_refunded()
    {
        var (s, service) = await ArrangeAsync();
        await service.HandleCallbackAsync(Succeeded(s, txn: "9001"));

        await service.HandleCallbackAsync(Succeeded(s, txn: "9555"));   // customer paid on a second card page

        var refund = Assert.Single(s.Refunds.Extra);
        Assert.Equal("9555", refund.Transaction);
    }

    [Fact]
    public async Task Unpaid_orders_are_cancelled_when_the_hold_ends_and_the_stock_returns()
    {
        var (s, service) = await ArrangeAsync();
        var order = await s.Db.Orders.FirstAsync(o => o.Id == s.Order.Id);
        order.CreatedAt = DateTime.UtcNow.AddMinutes(-60);
        await s.Db.SaveChangesAsync();

        var expired = await service.ExpireUnpaidOrdersAsync();

        Assert.Equal(1, expired);
        var after = await s.Db.Orders.Include(o => o.Payment).Include(o => o.StockReservations).FirstAsync(o => o.Id == s.Order.Id);
        Assert.Equal(OrderStatus.Cancelled, after.OrderStatus);
        Assert.Equal(PaymentStatus.Cancelled, after.Payment!.PaymentStatus);
        Assert.All(after.StockReservations, r => Assert.Equal(StockReservationStatus.Expired, r.Status));
        Assert.Equal(5, (await s.Db.ProductVariants.FirstAsync(v => v.Id == s.VariantId)).StockQuantity);
    }

    [Fact]
    public async Task Starting_a_payment_opens_one_session_for_the_whole_checkout()
    {
        var (s, service) = await ArrangeAsync();
        var customer = await s.Db.Users.FirstOrDefaultAsync(u => u.Id == s.Order.CustomerId);
        if (customer is null)
        {
            s.Db.Users.Add(new Athathi.Models.Entities.Identity.ApplicationUser
                { Id = s.Order.CustomerId, FullName = "Nour Ahmed", UserName = "n@test.local", Email = "n@test.local" });
            await s.Db.SaveChangesAsync();
        }

        var url = await service.StartPaymentAsync(s.Order.Id, s.Order.CustomerId);

        Assert.StartsWith("https://accept.paymob.com/", url);
        var request = Assert.Single(s.Paymob.Sessions);
        Assert.Equal(4550m, request.Amount);
        Assert.StartsWith(s.Order.CheckoutGroupId.ToString("N"), request.MerchantOrderId);
        Assert.Equal("777", (await s.Db.Payments.FirstAsync()).GatewayReference);
    }
}
