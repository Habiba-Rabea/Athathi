using Athathi.Data;
using Athathi.Integrations.Payments;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

/// <summary>
/// Refunds go back to the customer's CARD through Paymob (partial or full, against the shared checkout transaction).
/// Rules:
///  - never refund more than the order's payment (completed + in-flight refunds are counted);
///  - a refund whose outcome is unknown stays Processing and is not re-sent blindly (no double refunds);
///  - when a refund completes the vendor payout is recalculated, so the vendor is never paid for refunded money.
/// </summary>
public class RefundService : IRefundService
{
    private readonly ApplicationDbContext _db;
    private readonly IPaymobCardService _paymob;
    private readonly INotificationService _notifications;
    private readonly IAuditLogService _audit;
    private readonly IPayoutService _payouts;
    private readonly IHostEnvironment _env;
    private readonly ILogger<RefundService> _log;

    public RefundService(ApplicationDbContext db, IPaymobCardService paymob, INotificationService notifications,
        IAuditLogService audit, IPayoutService payouts, IHostEnvironment env, ILogger<RefundService> log)
    {
        _db = db; _paymob = paymob; _notifications = notifications; _audit = audit; _payouts = payouts; _env = env; _log = log;
    }

    public async Task<Guid> CreateAsync(Guid returnRequestId, decimal amount, string reason)
    {
        if (amount <= 0) throw new InvalidOperationException("The refund amount has to be positive.");
        if (!await _db.ReturnRequests.AnyAsync(r => r.Id == returnRequestId))
            throw new InvalidOperationException("Return request not found.");

        var refund = new Refund
        {
            ReturnRequestId = returnRequestId, Amount = amount, Reason = reason.Trim(), RefundStatus = RefundStatus.Pending
        };
        _db.Refunds.Add(refund);
        await _db.SaveChangesAsync();
        return refund.Id;
    }

    // ───────────────────────── send to Paymob ─────────────────────────
    public async Task<RefundStatus> ProcessAsync(Guid refundId)
    {
        var refund = await LoadRefund().FirstOrDefaultAsync(r => r.Id == refundId)
            ?? throw new InvalidOperationException("Refund not found.");

        if (refund.RefundStatus == RefundStatus.Completed) return RefundStatus.Completed;
        if (refund.RefundStatus == RefundStatus.Processing) return RefundStatus.Processing;   // never send twice

        var order = refund.ReturnRequest.Order;
        var payment = order.Payment;

        if (payment is null || payment.PaymentStatus is not (PaymentStatus.Successful or PaymentStatus.PartiallyRefunded)
            || string.IsNullOrEmpty(payment.GatewayTransactionId))
            return await FailAsync(refund, "There is no successful card payment to refund.");

        var alreadyCommitted = await _db.Refunds
            .Where(r => r.ReturnRequest.OrderId == order.Id && r.Id != refund.Id
                        && (r.RefundStatus == RefundStatus.Completed || r.RefundStatus == RefundStatus.Processing))
            .SumAsync(r => (decimal?)r.Amount) ?? 0m;
        if (alreadyCommitted + refund.Amount > payment.Amount)
            return await FailAsync(refund, "The refund is bigger than what the customer paid for this order.");

        refund.RefundStatus = RefundStatus.Processing;   // claim it before talking to Paymob
        await _db.SaveChangesAsync();

        if (!_paymob.IsConfigured)
        {
            if (!_env.IsDevelopment())
                return await FailAsync(refund, "Card refunds are not available: the payment provider is not configured.");
            await CompleteAsync(refund, "DEV-SIMULATED");   // Development only
            return RefundStatus.Completed;
        }

        if (!long.TryParse(payment.GatewayTransactionId, out var transactionId))
            return await FailAsync(refund, "The recorded payment transaction is not a Paymob transaction.");

        var result = await _paymob.RefundAsync(transactionId, refund.Amount);
        if (result.Succeeded)
        {
            await CompleteAsync(refund, result.RefundTransactionId);
            return RefundStatus.Completed;
        }
        if (result.OutcomeUnknown)
        {
            // We cannot tell whether Paymob refunded: keep it Processing. The refund callback (or an admin checking the
            // Paymob dashboard) settles it. Sending it again could refund the customer twice.
            await _audit.LogAsync(null, "RefundOutcomeUnknown", nameof(Refund), refund.Id,
                "Paymob did not answer. Verify in the Paymob dashboard before doing anything else.");
            return RefundStatus.Processing;
        }
        return await FailAsync(refund, result.Error ?? "The payment provider refused the refund.");
    }

    private async Task<RefundStatus> FailAsync(Refund refund, string message)
    {
        refund.RefundStatus = RefundStatus.Failed;
        refund.ProcessedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        _log.LogWarning("Refund {Refund} failed: {Message}", refund.Id, message);
        await _audit.LogAsync(null, "RefundFailed", nameof(Refund), refund.Id, message);
        return RefundStatus.Failed;
    }

    private async Task CompleteAsync(Refund refund, string? gatewayReference)
    {
        var order = refund.ReturnRequest.Order;
        var payment = order.Payment;

        refund.RefundStatus = RefundStatus.Completed;
        refund.ProcessedAt = DateTime.UtcNow;
        refund.GatewayRefundReference = gatewayReference;

        if (payment is not null)
        {
            var refundedBefore = await _db.Refunds
                .Where(r => r.ReturnRequest.OrderId == order.Id && r.Id != refund.Id && r.RefundStatus == RefundStatus.Completed)
                .SumAsync(r => (decimal?)r.Amount) ?? 0m;
            payment.PaymentStatus = refundedBefore + refund.Amount >= payment.Amount
                ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;
        }

        // A delivered order that had money returned becomes partially refunded: reviews and returns stay possible.
        if (order.OrderStatus == OrderStatus.Delivered)
        {
            _db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = order.Id, OldStatus = OrderStatus.Delivered, NewStatus = OrderStatus.PartiallyRefunded,
                Notes = "A refund was completed for returned pieces.", ChangedAt = DateTime.UtcNow
            });
            order.OrderStatus = OrderStatus.PartiallyRefunded;
        }
        await _db.SaveChangesAsync();

        // The vendor's money is recalculated (or cancelled, or flagged when already paid).
        await _payouts.RecalculateAfterRefundAsync(order.Id);
        await _audit.LogAsync(null, "Refunded", nameof(Refund), refund.Id, $"Amount: {refund.Amount} - order: {order.OrderNumber}");
        await _notifications.NotifyAsync(order.CustomerId, NotificationType.ReturnUpdate,
            "Your refund was completed",
            $"{refund.Amount:0.00} {order.Currency} was refunded to your card for order {order.OrderNumber}.",
            nameof(Refund), refund.Id);
    }

    // ───────────────────────── Paymob refund callback ─────────────────────────
    public async Task<bool> ApplyGatewayCallbackAsync(string refundTransactionId, string? parentTransactionId, long amountCents, bool success)
    {
        var refund = await LoadRefund().FirstOrDefaultAsync(r => r.GatewayRefundReference == refundTransactionId);

        if (refund is null && !string.IsNullOrEmpty(parentTransactionId))
        {
            // Paymob answered our request too late / never: match the in-flight refund by transaction + amount.
            var candidates = await LoadRefund()
                .Where(r => r.RefundStatus == RefundStatus.Processing && r.GatewayRefundReference == null
                            && r.ReturnRequest.Order.Payment!.GatewayTransactionId == parentTransactionId)
                .ToListAsync();
            refund = candidates.FirstOrDefault(r => PaymobCardService.ToCents(r.Amount) == amountCents);
        }
        if (refund is null) return false;   // a refund made outside our system (e.g. from the Paymob dashboard)

        if (refund.RefundStatus == RefundStatus.Completed) return true;   // we already know

        if (success) await CompleteAsync(refund, refundTransactionId);
        else await FailAsync(refund, "The payment provider reported that the refund failed.");
        return true;
    }

    // ───────────────────────── refunds without a return request ─────────────────────────
    public async Task<bool> RefundExtraAsync(Guid paymentId, string transactionId, decimal amount, string reason, bool markPaymentRefunded)
    {
        try
        {
            var payment = await _db.Payments.Include(p => p.Order).FirstOrDefaultAsync(p => p.Id == paymentId);
            if (payment is null) return false;

            PaymobRefundResult result;
            if (!_paymob.IsConfigured)
            {
                // Development simulator only (transaction ids made by SimulateSuccessAsync start with "SIM-").
                if (!_env.IsDevelopment() || !transactionId.StartsWith("SIM-", StringComparison.Ordinal)) return false;
                result = new PaymobRefundResult(true, "DEV-SIMULATED", null, false);
            }
            else if (!long.TryParse(transactionId, out var txn))
            {
                await _audit.LogAsync(null, "AutoRefundFailed", nameof(Payment), payment.Id, "Invalid transaction id.");
                return false;
            }
            else result = await _paymob.RefundAsync(txn, amount);

            if (result.Succeeded)
            {
                if (markPaymentRefunded)
                {
                    payment.PaymentStatus = PaymentStatus.Refunded;
                    payment.FailureReason = Truncate($"Refunded automatically: {reason}", 300);
                    await _db.SaveChangesAsync();
                }
                await _audit.LogAsync(null, "AutoRefund", nameof(Payment), payment.Id, $"{amount:0.00} {payment.Currency} - {reason}");
                await _notifications.NotifyAsync(payment.Order.CustomerId, NotificationType.PaymentUpdate,
                    "Your money was returned",
                    $"{amount:0.00} {payment.Currency} was returned to your card ({reason}).", nameof(Order), payment.OrderId);
                return true;
            }

            if (result.OutcomeUnknown && markPaymentRefunded)
            {
                // Stop the automatic retry: a blind second refund could pay the customer twice.
                payment.FailureReason = "REFUND_UNKNOWN: verify in the Paymob dashboard.";
                await _db.SaveChangesAsync();
            }
            await _audit.LogAsync(null, result.OutcomeUnknown ? "AutoRefundUnknown" : "AutoRefundFailed", nameof(Payment), payment.Id,
                result.Error ?? "The payment provider refused the refund.");
            return false;
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Automatic refund for payment {Payment} failed unexpectedly", paymentId);
            return false;
        }
    }

    public async Task<IReadOnlyList<Refund>> ListAsync(Guid returnRequestId) =>
        await _db.Refunds.AsNoTracking().Where(r => r.ReturnRequestId == returnRequestId)
            .OrderByDescending(r => r.CreatedAt).ToListAsync();

    private IQueryable<Refund> LoadRefund() =>
        _db.Refunds.Include(r => r.ReturnRequest).ThenInclude(r => r.Order).ThenInclude(o => o.Payment);

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
