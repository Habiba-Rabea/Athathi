using Athathi.Data;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

// The money side of an order:
//   net item price = (bought quantity - refunded quantity) x the price snapshot
//   commission      = 10% of each net line, rounded per line
//   gross           = net items + shipping (the vendor delivers, so shipping is not commissionable)
//   net             = gross - commission
// The rate is fixed for every order (Commission:DefaultRatePercent, 10% by default) and is read when the
// payout is created or recalculated, not when the customer buys.
public class PayoutService : IPayoutService
{
    private const decimal DefaultRatePercent = 10m;

    private readonly ApplicationDbContext _db;
    private readonly INotificationService _notifications;
    private readonly IAuditLogService _audit;
    private readonly IConfiguration _config;

    public PayoutService(ApplicationDbContext db, INotificationService notifications,
        IAuditLogService audit, IConfiguration config)
    { _db = db; _notifications = notifications; _audit = audit; _config = config; }

    private decimal CommissionRatePercent =>
        Math.Clamp(_config.GetValue("Commission:DefaultRatePercent", DefaultRatePercent), 0m, 100m);

    private bool AutoApprove => _config.GetValue("Payouts:AutoApprove", false);

    public async Task<VendorPayout?> TryGenerateAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var order = await _db.Orders.Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order is null) return null;
        if (order.OrderStatus is not (OrderStatus.Delivered or OrderStatus.PartiallyRefunded)) return null;

        var now = DateTime.UtcNow;
        if (order.ReturnWindowEndsAt is null || order.ReturnWindowEndsAt > now) return null;
        if (await HasActiveReturnAsync(orderId, cancellationToken)) return null;
        if (await _db.VendorPayouts.AnyAsync(p => p.OrderId == orderId, cancellationToken)) return null;

        // Delivered by the vendor/admin and nobody objected during the window: confirm it automatically.
        if (order.DeliveryConfirmedAt is null)
        {
            order.DeliveryConfirmedAt = order.DeliveredAt ?? now;
            order.DeliveryConfirmationType ??= "Auto";
        }

        var amounts = await CalculateAsync(order, cancellationToken);
        if (amounts.AllReturned) return null;   // everything went back: nothing is owed

        var payout = new VendorPayout
        {
            OrderId = order.Id,
            VendorProfileId = order.VendorProfileId,
            ItemsSubtotal = amounts.ItemsSubtotal,
            ShippingAmount = amounts.ShippingAmount,
            GrossAmount = amounts.Gross,
            CommissionRate = amounts.EffectiveRate,
            CommissionAmount = amounts.Commission,
            NetAmount = amounts.Net,
            Status = AutoApprove ? PayoutStatus.Approved : PayoutStatus.Pending
        };
        _db.VendorPayouts.Add(payout);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Another run created it first (unique OrderId): keep the existing payout.
            _db.Entry(payout).State = EntityState.Detached;
            return null;
        }

        await _audit.LogAsync(null, "PayoutCreated", nameof(VendorPayout), payout.Id,
            $"Order {order.OrderNumber}: items {payout.ItemsSubtotal:0.00}, shipping {payout.ShippingAmount:0.00}, gross {payout.GrossAmount:0.00}, commission {payout.CommissionAmount:0.00}, net {payout.NetAmount:0.00}.");

        var vendorUserId = await VendorUserIdAsync(payout.VendorProfileId);
        if (vendorUserId != Guid.Empty)
            await _notifications.NotifyAsync(vendorUserId, NotificationType.PayoutUpdate,
                AutoApprove ? "Your payout is approved" : "Your payout is ready",
                AutoApprove
                    ? $"Order {order.OrderNumber}: {payout.NetAmount:0.00} {order.Currency} is approved for transfer."
                    : $"Order {order.OrderNumber}: {payout.NetAmount:0.00} {order.Currency} will be transferred after the admin approves it.",
                nameof(VendorPayout), payout.Id);

        return payout;
    }

    public async Task<int> GenerateDueAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var activeStatuses = new[] { ReturnStatus.Pending, ReturnStatus.UnderReview, ReturnStatus.Approved };

        var orderIds = await _db.Orders.AsNoTracking()
            .Where(o => (o.OrderStatus == OrderStatus.Delivered || o.OrderStatus == OrderStatus.PartiallyRefunded)
                && o.ReturnWindowEndsAt != null && o.ReturnWindowEndsAt <= now
                && !_db.VendorPayouts.Any(p => p.OrderId == o.Id)
                && !_db.ReturnRequests.Any(r => r.OrderId == o.Id && activeStatuses.Contains(r.Status)))
            .OrderBy(o => o.ReturnWindowEndsAt)
            .Take(200)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);

        var created = 0;
        foreach (var orderId in orderIds)
            if (await TryGenerateAsync(orderId, cancellationToken) is not null) created++;
        return created;
    }

    public async Task RecalculateAfterRefundAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var payout = await _db.VendorPayouts.FirstOrDefaultAsync(p => p.OrderId == orderId, cancellationToken);
        if (payout is null) return;   // not generated yet: the refund is already inside the calculation

        if (payout.Status == PayoutStatus.Paid)
        {
            // The money already left the platform. It cannot be taken back automatically.
            await _audit.LogAsync(null, "REFUND_AFTER_PAYOUT_PAID", nameof(VendorPayout), payout.Id,
                $"Refund completed after the payout of order {orderId} was paid. Settle it manually.");
            await NotifyAdminsAsync("Refund after a paid payout",
                $"A refund was completed after payout {payout.Id} was paid (order {orderId}). Settle it manually.");
            return;
        }

        if (payout.Status == PayoutStatus.Cancelled) return;

        var order = await _db.Orders.Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order is null) return;

        var amounts = await CalculateAsync(order, cancellationToken);
        if (amounts.AllReturned)
        {
            payout.ItemsSubtotal = 0;
            payout.ShippingAmount = 0;
            payout.GrossAmount = 0;
            payout.CommissionAmount = 0;
            payout.NetAmount = 0;
            payout.CommissionRate = 0;
            payout.Status = PayoutStatus.Cancelled;
        }
        else
        {
            payout.ItemsSubtotal = amounts.ItemsSubtotal;
            payout.ShippingAmount = amounts.ShippingAmount;
            payout.GrossAmount = amounts.Gross;
            payout.CommissionAmount = amounts.Commission;
            payout.NetAmount = amounts.Net;
            payout.CommissionRate = amounts.EffectiveRate;
        }

        await _db.SaveChangesAsync(cancellationToken);

        await _audit.LogAsync(null, "PayoutRecalculated", nameof(VendorPayout), payout.Id,
            $"Order {order.OrderNumber} after a refund: items {payout.ItemsSubtotal:0.00}, shipping {payout.ShippingAmount:0.00}, gross {payout.GrossAmount:0.00}, commission {payout.CommissionAmount:0.00}, net {payout.NetAmount:0.00}, status {payout.Status}.");

        var vendorUserId = await VendorUserIdAsync(payout.VendorProfileId);
        if (vendorUserId != Guid.Empty)
            await _notifications.NotifyAsync(vendorUserId, NotificationType.PayoutUpdate,
                payout.Status == PayoutStatus.Cancelled ? "Your payout was cancelled" : "Your payout was adjusted",
                payout.Status == PayoutStatus.Cancelled
                    ? $"All pieces of order {order.OrderNumber} were returned, so nothing is owed for it."
                    : $"Order {order.OrderNumber} after a return: net {payout.NetAmount:0.00} {order.Currency}.",
                nameof(VendorPayout), payout.Id);
    }

    public async Task<IReadOnlyList<VendorPayout>> ListForAdminAsync() =>
        await _db.VendorPayouts.AsNoTracking()
            .Include(p => p.VendorProfile)
            .Include(p => p.Order)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

    public async Task ApproveAsync(Guid payoutId, Guid adminUserId)
    {
        var payout = await _db.VendorPayouts.FirstOrDefaultAsync(p => p.Id == payoutId)
            ?? throw new InvalidOperationException("Payout not found.");
        if (payout.Status != PayoutStatus.Pending)
            throw new InvalidOperationException("Only a pending payout can be approved.");

        payout.Status = PayoutStatus.Approved;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(adminUserId, "PayoutApproved", nameof(VendorPayout), payout.Id,
            $"Net {payout.NetAmount:0.00}.");

        var vendorUserId = await VendorUserIdAsync(payout.VendorProfileId);
        if (vendorUserId != Guid.Empty)
            await _notifications.NotifyAsync(vendorUserId, NotificationType.PayoutUpdate,
                "Your payout is approved",
                $"{payout.NetAmount:0.00} will be transferred to your account.", nameof(VendorPayout), payout.Id);
    }

    public async Task MarkPaidAsync(Guid payoutId, Guid adminUserId, string reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
            throw new InvalidOperationException("Enter the transfer reference.");

        var payout = await _db.VendorPayouts.FirstOrDefaultAsync(p => p.Id == payoutId)
            ?? throw new InvalidOperationException("Payout not found.");
        if (payout.Status != PayoutStatus.Approved)
            throw new InvalidOperationException("Only an approved payout can be marked as paid.");

        payout.Status = PayoutStatus.Paid;
        payout.PaidOutAt = DateTime.UtcNow;
        payout.PayoutReference = reference.Trim();
        await _db.SaveChangesAsync();
        await _audit.LogAsync(adminUserId, "PayoutPaid", nameof(VendorPayout), payout.Id,
            $"Net {payout.NetAmount:0.00}, reference {payout.PayoutReference}.");

        var vendorUserId = await VendorUserIdAsync(payout.VendorProfileId);
        if (vendorUserId != Guid.Empty)
            await _notifications.NotifyAsync(vendorUserId, NotificationType.PayoutUpdate,
                "Your payout was transferred",
                $"{payout.NetAmount:0.00} was sent (reference {payout.PayoutReference}).", nameof(VendorPayout), payout.Id);
    }

    private Task<bool> HasActiveReturnAsync(Guid orderId, CancellationToken cancellationToken) =>
        _db.ReturnRequests.AnyAsync(r => r.OrderId == orderId &&
            (r.Status == ReturnStatus.Pending || r.Status == ReturnStatus.UnderReview || r.Status == ReturnStatus.Approved),
            cancellationToken);

    private async Task<PayoutAmounts> CalculateAsync(Order order, CancellationToken cancellationToken)
    {
        // Only quantities whose refund was actually completed reduce the vendor's money.
        var refunded = await _db.ReturnItems
            .Where(i => i.ReturnRequest.OrderId == order.Id &&
                i.ReturnRequest.Refunds.Any(f => f.RefundStatus == RefundStatus.Completed))
            .GroupBy(i => i.OrderItemId)
            .Select(g => new { OrderItemId = g.Key, Quantity = g.Sum(i => i.Quantity) })
            .ToDictionaryAsync(x => x.OrderItemId, x => x.Quantity, cancellationToken);

        var rate = CommissionRatePercent;
        var netItems = 0m;
        var commission = 0m;
        var allReturned = order.Items.Count > 0;

        foreach (var item in order.Items)
        {
            var returned = refunded.GetValueOrDefault(item.Id);
            var netQuantity = Math.Max(0, item.Quantity - returned);
            if (netQuantity == 0) continue;

            allReturned = false;
            var line = netQuantity * item.UnitPrice;
            netItems += line;
            commission += Math.Round(line * rate / 100m, 2, MidpointRounding.AwayFromZero);
        }

        if (allReturned) return new PayoutAmounts(0, 0, 0, 0, 0, 0, true);

        var shippingAmount = Math.Max(0m, order.ShippingCost);
        var gross = netItems + shippingAmount;
        var net = gross - commission;
        var effectiveRate = netItems == 0 ? 0 : Math.Round(commission / netItems * 100m, 2, MidpointRounding.AwayFromZero);
        return new PayoutAmounts(netItems, shippingAmount, gross, commission, net, effectiveRate, false);
    }

    private async Task<Guid> VendorUserIdAsync(Guid vendorProfileId) =>
        await _db.VendorProfiles.AsNoTracking().Where(v => v.Id == vendorProfileId)
            .Select(v => v.UserId).FirstOrDefaultAsync();

    private async Task NotifyAdminsAsync(string title, string message)
    {
        var adminRole = await _db.Roles.FirstOrDefaultAsync(r => r.Name == nameof(UserRole.Admin));
        if (adminRole is null) return;

        var adminIds = await _db.UserRoles.Where(ur => ur.RoleId == adminRole.Id)
            .Select(ur => ur.UserId).ToListAsync();
        foreach (var adminId in adminIds)
            await _notifications.NotifyAsync(adminId, NotificationType.PayoutUpdate, title, message);
    }

    private record PayoutAmounts(
        decimal ItemsSubtotal,
        decimal ShippingAmount,
        decimal Gross,
        decimal Commission,
        decimal Net,
        decimal EffectiveRate,
        bool AllReturned);
}
