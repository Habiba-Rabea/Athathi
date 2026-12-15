using Athathi.Data;
using Athathi.Integrations.Payments;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Orders;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace Athathi.Services.Implementations;

/// <summary>
/// Card payments (Paymob). One checkout = one charge, even when it contains several vendor orders.
///   merchant_order_id sent to Paymob = "{CheckoutGroupId:N}-{attempt}"
///   Payment.GatewayReference         = Paymob order id
///   Payment.GatewayTransactionId     = Paymob transaction id (set when the card was charged; shared by the checkout)
/// </summary>
public class PaymentService : IPaymentService
{
    private const int ExpiryGraceMinutes = 2;   // lets a callback that is a little late still win against the clean-up job

    private readonly ApplicationDbContext _db;
    private readonly IPaymobCardService _paymob;
    private readonly IStockService _stock;
    private readonly IRefundService _refunds;
    private readonly INotificationService _notifications;
    private readonly IAuditLogService _audit;
    private readonly PaymobCardOptions _options;
    private readonly IHostEnvironment _env;
    private readonly ILogger<PaymentService> _log;

    public PaymentService(ApplicationDbContext db, IPaymobCardService paymob, IStockService stock, IRefundService refunds,
        INotificationService notifications, IAuditLogService audit, IOptions<PaymobCardOptions> options,
        IHostEnvironment env, ILogger<PaymentService> log)
    {
        _db = db; _paymob = paymob; _stock = stock; _refunds = refunds; _notifications = notifications;
        _audit = audit; _options = options.Value; _env = env; _log = log;
    }

    // Everything that must happen AFTER the database commit (slow or external work).
    private sealed class AfterCommit
    {
        public List<(Guid PaymentId, string TransactionId, decimal Amount, string Reason, bool MarkPaymentRefunded)> Refunds { get; } = new();
        public List<(Guid UserId, NotificationType Type, string Title, string Message, Guid OrderId)> Notices { get; } = new();
        public List<(string Action, Guid PaymentId, string Details)> Alerts { get; } = new();
    }

    // ───────────────────────── payment page ─────────────────────────
    public async Task<PayPageViewModel?> GetPayPageAsync(Guid orderId, Guid customerId, bool placed, bool returned = false)
    {
        var anchor = await _db.Orders.AsNoTracking()
            .Where(o => o.Id == orderId && o.CustomerId == customerId)
            .Select(o => new { o.CheckoutGroupId, o.Currency }).FirstOrDefaultAsync();
        if (anchor is null) return null;

        var orders = await _db.Orders.AsNoTracking()
            .Include(o => o.Items).Include(o => o.Payment).Include(o => o.VendorProfile)
            .Include(o => o.StockReservations)
            .Where(o => o.CheckoutGroupId == anchor.CheckoutGroupId && o.CustomerId == customerId)
            .OrderBy(o => o.CreatedAt).ToListAsync();

        var activeHolds = orders.Where(o => o.OrderStatus == OrderStatus.Pending)
            .SelectMany(o => o.StockReservations).Where(r => r.Status == StockReservationStatus.Active).ToList();

        return new PayPageViewModel
        {
            AnchorOrderId = orderId,
            Placed = placed,
            Returned = returned,
            Currency = anchor.Currency,
            CardPaymentAvailable = _paymob.IsConfigured,
            AllowSimulation = SimulationAllowed,
            PayBeforeUtc = activeHolds.Count > 0
                ? DateTime.SpecifyKind(activeHolds.Min(r => r.ExpiresAt), DateTimeKind.Utc)
                : null,
            Orders = orders.Select(o => new PayOrderViewModel
            {
                OrderId = o.Id,
                OrderNumber = o.OrderNumber,
                VendorName = o.VendorProfile.StoreName,
                OrderStatus = o.OrderStatus,
                PaymentStatus = o.Payment?.PaymentStatus,
                FailureReason = o.Payment?.FailureReason,
                Subtotal = o.Subtotal,
                ShippingCost = o.ShippingCost,
                Items = o.Items.Select(i => new PayItemViewModel
                {
                    Name = i.ProductNameSnapshot,
                    Variant = i.VariantSnapshot,
                    Quantity = i.Quantity,
                    LineTotal = i.LineTotal
                }).ToList()
            }).ToList()
        };
    }

    // ───────────────────────── start a card payment ─────────────────────────
    public async Task<string?> StartPaymentAsync(Guid orderId, Guid customerId)
    {
        var anchor = await _db.Orders.AsNoTracking()
            .Where(o => o.Id == orderId && o.CustomerId == customerId)
            .Select(o => new { o.CheckoutGroupId }).FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("Order not found.");

        var orders = await _db.Orders
            .Include(o => o.Items)
            .Include(o => o.Payment)
            .Include(o => o.StockReservations)
            .Include(o => o.Customer)
            .Where(o => o.CheckoutGroupId == anchor.CheckoutGroupId && o.CustomerId == customerId)
            .OrderBy(o => o.CreatedAt).ToListAsync();

        var payable = orders.Where(o => o.OrderStatus == OrderStatus.Pending
                                        && o.Payment is { PaymentStatus: PaymentStatus.Pending }).ToList();
        if (payable.Count == 0) return null;   // already paid, or cancelled

        // The pieces must still be held for the customer, otherwise the price could be charged for stock that is gone.
        var now = DateTime.UtcNow;
        var stillHeld = payable.All(o => o.StockReservations.Any(r => r.Status == StockReservationStatus.Active)
                                         && o.StockReservations.Where(r => r.Status == StockReservationStatus.Active).All(r => r.ExpiresAt > now));
        if (!stillHeld)
            throw new InvalidOperationException("The time to pay for this order has ended and the pieces were released. Please place the order again.");

        // Re-verify totals on the server from each order's items snapshot and shipping cost before charging.
        foreach (var order in payable)
        {
            var itemsSubtotal = order.Items.Sum(i => i.UnitPrice * i.Quantity);
            var expectedTotal = itemsSubtotal + Math.Max(0m, order.ShippingCost);

            if (order.Payment!.Amount != expectedTotal)
            {
                order.Payment.Amount = expectedTotal;
            }
        }

        var first = payable[0];
        var (firstName, lastName) = SplitName(first.RecipientName);
        var billing = new PaymobBillingData(firstName, lastName, first.Customer.Email ?? "", first.RecipientPhone,
            first.ShippingStreet, first.ShippingBuilding, first.ShippingApartment ?? "NA", first.ShippingCity);

        var remaining = (int)(payable.SelectMany(o => o.StockReservations).Where(r => r.Status == StockReservationStatus.Active)
            .Min(r => r.ExpiresAt) - now).TotalSeconds;
        var expiration = Math.Max(60, Math.Min(_options.PaymentKeyExpirationSeconds, remaining));

        // A new merchant_order_id per attempt: Paymob refuses to register the same one twice.
        var merchantOrderId = $"{anchor.CheckoutGroupId:N}-{Guid.NewGuid().ToString("N")[..6]}";
        var session = await _paymob.CreateCardSessionAsync(new PaymobCardSessionRequest(
            merchantOrderId, payable.Sum(o => o.Payment!.Amount), first.Currency, billing, expiration));

        foreach (var order in payable)
        {
            order.Payment!.GatewayReference = session.PaymobOrderId;
            order.Payment.PaymentMethod = PaymentMethod.Card;
            order.Payment.FailureReason = null;
        }
        await _db.SaveChangesAsync();
        return session.IframeUrl;
    }

    // ───────────────────────── Paymob callback ─────────────────────────
    public async Task<PaymentCallbackResult> HandleCallbackAsync(PaymobEvent evt)
    {
        if (evt.EventType == "payment.pending") return PaymentCallbackResult.Ignored;

        // Card only: a callback from any other integration (wallet, cash...) is never applied.
        if (_paymob.IsConfigured && !string.IsNullOrEmpty(evt.IntegrationId) &&
            evt.IntegrationId != _options.EffectiveCardIntegrationId)
        {
            _log.LogWarning("Paymob callback {Event} ignored: integration {Integration} is not the card integration.",
                evt.EventId, evt.IntegrationId);
            return PaymentCallbackResult.Rejected;
        }

        // Fast path for an event we already handled (the unique index below is the real guarantee).
        if (await _db.PaymentWebhookEvents.AnyAsync(e => e.GatewayEventId == evt.EventId))
            return PaymentCallbackResult.Duplicate;

        var isRefund = evt.EventType.StartsWith("refund.", StringComparison.Ordinal);
        List<Payment> payments;
        Payment? anchor;
        if (isRefund)
        {
            anchor = string.IsNullOrEmpty(evt.ParentTransactionId) ? null
                : await _db.Payments.FirstOrDefaultAsync(p => p.GatewayTransactionId == evt.ParentTransactionId);
            payments = anchor is null ? new() : new() { anchor };
        }
        else
        {
            payments = await LoadCheckoutPaymentsAsync(evt.Reference);
            anchor = payments.OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).FirstOrDefault();
        }
        if (anchor is null)
        {
            _log.LogWarning("Paymob callback {Event} does not match any payment (reference {Reference}).", evt.EventId, evt.Reference);
            return PaymentCallbackResult.UnknownPayment;
        }

        var after = new AfterCommit();
        var outcome = PaymentCallbackResult.Processed;
        var tx = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync() : null;
        try
        {
            var ledger = new PaymentWebhookEvent
            {
                PaymentId = anchor.Id,
                GatewayEventId = evt.EventId,
                EventType = evt.EventType,
                // a reference to the transaction (never the raw payload, never card data)
                PayloadReference = $"txn:{evt.TransactionId};order:{evt.PaymobOrderId};ref:{evt.Reference}",
                ReceivedAt = DateTime.UtcNow,
                ProcessingStatus = "Received"
            };
            _db.PaymentWebhookEvents.Add(ledger);
            try { await _db.SaveChangesAsync(); }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                // Another request inserted the same event first: it does the work, we do nothing.
                _db.Entry(ledger).State = EntityState.Detached;
                if (tx is not null) await tx.RollbackAsync();
                return PaymentCallbackResult.Duplicate;
            }

            var now = DateTime.UtcNow;
            string status;
            if (isRefund)
                status = await _refunds.ApplyGatewayCallbackAsync(evt.TransactionId!, evt.ParentTransactionId, evt.AmountCents,
                    evt.EventType == "refund.succeeded") ? "Processed" : "Ignored";
            else if (evt.EventType == "payment.succeeded")
                status = ApplySuccess(evt, payments, now, after);
            else
                status = ApplyFailure(evt, payments, now, after);

            ledger.ProcessingStatus = status;
            ledger.ProcessedAt = now;
            await _db.SaveChangesAsync();
            if (tx is not null) await tx.CommitAsync();
            if (status == "Ignored") outcome = PaymentCallbackResult.Ignored;
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync();
            throw;
        }
        finally
        {
            tx?.Dispose();
        }

        await RunAfterCommitAsync(after);
        return outcome;
    }

    // payment.succeeded ───────────────────────────────────────────────
    private string ApplySuccess(PaymobEvent evt, List<Payment> checkout, DateTime now, AfterCommit after)
    {
        var targets = checkout.Where(p => p.PaymentStatus is PaymentStatus.Pending or PaymentStatus.Failed or PaymentStatus.Cancelled).ToList();

        if (targets.Count == 0)
        {
            // Nothing is waiting for money. If this is a DIFFERENT transaction than the one we recorded, the customer was
            // charged twice (two card pages opened): give the extra charge back.
            var paid = checkout.FirstOrDefault(p => p.PaymentStatus != PaymentStatus.Pending);
            if (paid is not null && !string.IsNullOrEmpty(evt.TransactionId) && paid.GatewayTransactionId != evt.TransactionId)
            {
                after.Refunds.Add((paid.Id, evt.TransactionId, evt.AmountCents / 100m, "Duplicate card charge", false));
                after.Alerts.Add(("DuplicateCharge", paid.Id, $"txn {evt.TransactionId} charged {evt.AmountCents / 100m}"));
                return "Processed";
            }
            return "Ignored";
        }

        // The callback is signed, but it must also match what WE asked the customer to pay.
        var expectedCents = targets.Sum(p => PaymobCardService.ToCents(p.Amount));
        if (evt.AmountCents != expectedCents ||
            !string.Equals(evt.Currency, targets[0].Currency, StringComparison.OrdinalIgnoreCase))
        {
            _log.LogError("Paymob callback {Event}: paid {Paid} {Currency} but {Expected} cents were expected. Nothing was applied.",
                evt.EventId, evt.AmountCents, evt.Currency, expectedCents);
            after.Alerts.Add(("PaymentAmountMismatch", targets[0].Id, $"event {evt.EventId}: paid {evt.AmountCents} expected {expectedCents}"));
            return "Failed";
        }

        foreach (var payment in targets)
        {
            var order = payment.Order;
            payment.GatewayTransactionId = evt.TransactionId;
            payment.PaymentMethod = PaymentMethod.Card;
            payment.PaymentStatus = PaymentStatus.Successful;
            payment.PaidAt = now;
            payment.FailureReason = null;

            var holds = order.StockReservations.ToList();
            var canConfirm = order.OrderStatus == OrderStatus.Pending && holds.Count > 0 && holds.All(h => h.Status == StockReservationStatus.Active);
            var late = !canConfirm && order.OrderStatus is OrderStatus.Pending or OrderStatus.Cancelled;

            if (canConfirm)
            {
                foreach (var hold in holds) _stock.ConfirmHold(hold, now);
                ConfirmOrder(order, now, "Card payment received.", after);
            }
            else if (late && _stock.TryReactivateHolds(holds, now))
            {
                // The customer paid after the hold ended but the pieces are still on the shelf: take them again.
                order.CancelledAt = null; order.CancellationReason = null;
                ConfirmOrder(order, now, "Card payment received after the hold ended; the pieces were reserved again.", after);
            }
            else
            {
                // Cannot deliver (out of stock now, or the order was already paid another way): keep the order cancelled
                // and send the money back automatically.
                foreach (var hold in holds) _stock.ReleaseHold(hold, now);
                if (order.OrderStatus != OrderStatus.Cancelled)
                    CancelOrder(order, now, "The payment arrived but the pieces are no longer available.", "Paid but out of stock.");
                payment.FailureReason = "REFUND_DUE: the order could not be fulfilled.";
                after.Refunds.Add((payment.Id, evt.TransactionId ?? "", payment.Amount, "Order could not be fulfilled", true));
                after.Notices.Add((order.CustomerId, NotificationType.PaymentUpdate, "We could not complete your order",
                    $"Order {order.OrderNumber}: the pieces ran out before your payment arrived. Your money is being returned to your card.", order.Id));
            }
        }
        return "Processed";
    }

    // payment.failed ──────────────────────────────────────────────────
    private string ApplyFailure(PaymobEvent evt, List<Payment> checkout, DateTime now, AfterCommit after)
    {
        var pending = checkout.Where(p => p.PaymentStatus == PaymentStatus.Pending).ToList();
        if (pending.Count == 0) return "Ignored";

        foreach (var payment in pending)
        {
            var order = payment.Order;
            payment.PaymentStatus = PaymentStatus.Failed;
            payment.FailureReason = Truncate(evt.FailureReason ?? "The card payment was not completed.", 300);

            if (order.OrderStatus == OrderStatus.Pending)
            {
                foreach (var hold in order.StockReservations) _stock.ReleaseHold(hold, now);   // the quantity goes back to stock
                CancelOrder(order, now, "The card payment failed.", payment.FailureReason);
                after.Notices.Add((order.CustomerId, NotificationType.PaymentUpdate, "Your payment did not go through",
                    $"Order {order.OrderNumber} was cancelled and the pieces were released. You can place it again.", order.Id));
            }
        }
        return "Processed";
    }

    private void ConfirmOrder(Order order, DateTime now, string note, AfterCommit after)
    {
        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            OldStatus = order.OrderStatus,
            NewStatus = OrderStatus.Confirmed,
            Notes = note,
            ChangedAt = now
        });
        order.OrderStatus = OrderStatus.Confirmed;
        order.PaidAt = now;
        order.UpdatedAt = now;
        after.Notices.Add((order.CustomerId, NotificationType.PaymentUpdate, "Payment received",
            $"We received your payment for order {order.OrderNumber}.", order.Id));
        if (order.VendorProfile?.UserId is { } vendorUserId && vendorUserId != Guid.Empty)
            after.Notices.Add((vendorUserId, NotificationType.OrderUpdate, "New paid order",
                $"Order {order.OrderNumber} is paid and ready to prepare.", order.Id));
    }

    private void CancelOrder(Order order, DateTime now, string reason, string? note)
    {
        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            OldStatus = order.OrderStatus,
            NewStatus = OrderStatus.Cancelled,
            Notes = note ?? reason,
            ChangedAt = now
        });
        order.OrderStatus = OrderStatus.Cancelled;
        order.CancelledAt = now;
        order.CancellationReason = reason;
        order.UpdatedAt = now;
    }

    // ───────────────────────── clean-up jobs ─────────────────────────
    public async Task<int> ExpireUnpaidOrdersAsync()
    {
        var limit = DateTime.UtcNow.AddMinutes(-(StockReservation.HoldMinutes + ExpiryGraceMinutes));
        var ids = await _db.Orders.AsNoTracking()
            .Where(o => o.OrderStatus == OrderStatus.Pending && o.CreatedAt < limit
                        && (o.Payment == null || o.Payment.PaymentStatus == PaymentStatus.Pending))
            .OrderBy(o => o.CreatedAt).Select(o => o.Id).Take(100).ToListAsync();

        var expired = 0;
        foreach (var id in ids)
        {
            try
            {
                var order = await _db.Orders.Include(o => o.Payment).Include(o => o.VendorProfile)
                    .Include(o => o.StockReservations).ThenInclude(r => r.ProductVariant)
                    .FirstOrDefaultAsync(o => o.Id == id && o.OrderStatus == OrderStatus.Pending);
                if (order is null) continue;

                var now = DateTime.UtcNow;
                foreach (var hold in order.StockReservations) _stock.ReleaseHold(hold, now, StockReservationStatus.Expired);
                if (order.Payment is { PaymentStatus: PaymentStatus.Pending } payment)
                {
                    payment.PaymentStatus = PaymentStatus.Cancelled;
                    payment.FailureReason = "The payment window ended.";
                }
                CancelOrder(order, now, "The payment window ended.", "No payment arrived in time; the pieces were released.");
                await _db.SaveChangesAsync();   // RowVersion on the reservation: if a payment won the race, this throws and we skip
                expired++;

                await TryNotifyAsync(order.CustomerId, NotificationType.PaymentUpdate, "Order cancelled",
                    $"Order {order.OrderNumber} was cancelled because it was not paid in time.", order.Id);
            }
            catch (DbUpdateConcurrencyException)
            {
                _db.ChangeTracker.Clear();
                _log.LogInformation("Order {Order} changed while expiring (a payment arrived): left as is.", id);
            }
        }
        return expired;
    }

    public async Task<int> RefundUnfulfilledPaymentsAsync()
    {
        var due = await _db.Payments.AsNoTracking()
            .Where(p => p.PaymentStatus == PaymentStatus.Successful && p.GatewayTransactionId != null
                        && p.FailureReason != null && p.FailureReason.StartsWith("REFUND_DUE")
                        && p.Order.OrderStatus == OrderStatus.Cancelled)
            .OrderBy(p => p.PaidAt).Take(50)
            .Select(p => new { p.Id, p.GatewayTransactionId, p.Amount }).ToListAsync();

        var refunded = 0;
        foreach (var p in due)
            if (await _refunds.RefundExtraAsync(p.Id, p.GatewayTransactionId!, p.Amount, "Order could not be fulfilled", markPaymentRefunded: true))
                refunded++;
        return refunded;
    }

    // ───────────────────────── helpers ─────────────────────────
    public async Task<Guid?> FindOrderIdByMerchantOrderAsync(string? merchantOrderId)
    {
        if (!TryParseCheckoutGroup(merchantOrderId, out var group)) return null;
        var id = await _db.Orders.AsNoTracking().Where(o => o.CheckoutGroupId == group)
            .OrderBy(o => o.CreatedAt).Select(o => (Guid?)o.Id).FirstOrDefaultAsync();
        return id;
    }

    private async Task<List<Payment>> LoadCheckoutPaymentsAsync(string reference)
    {
        IQueryable<Payment> query = _db.Payments
            .Include(p => p.Order).ThenInclude(o => o.VendorProfile)
            .Include(p => p.Order).ThenInclude(o => o.StockReservations).ThenInclude(r => r.ProductVariant);

        if (TryParseCheckoutGroup(reference, out var group))
            return await query.Where(p => p.Order.CheckoutGroupId == group).ToListAsync();

        // Older sessions used the payment id itself as merchant_order_id.
        if (Guid.TryParse(reference, out var paymentId))
        {
            var groupOfPayment = await _db.Payments.AsNoTracking().Where(p => p.Id == paymentId)
                .Select(p => (Guid?)p.Order.CheckoutGroupId).FirstOrDefaultAsync();
            if (groupOfPayment is { } g) return await query.Where(p => p.Order.CheckoutGroupId == g).ToListAsync();
        }
        return new List<Payment>();
    }

    /// <summary>"{32 hex}-{attempt}" -> the checkout group id.</summary>
    private static bool TryParseCheckoutGroup(string? reference, out Guid group)
    {
        group = default;
        if (string.IsNullOrWhiteSpace(reference) || reference.Length < 32) return false;
        return Guid.TryParseExact(reference[..32], "N", out group);
    }

    private bool SimulationAllowed => _env.IsDevelopment() && !_paymob.IsConfigured;

    public async Task SimulateSuccessAsync(Guid orderId, Guid customerId)
    {
        if (!SimulationAllowed) throw new InvalidOperationException("Payment simulation is only available in Development.");

        var anchor = await _db.Orders.AsNoTracking().Where(o => o.Id == orderId && o.CustomerId == customerId)
            .Select(o => new { o.CheckoutGroupId }).FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("Order not found.");
        var payments = await _db.Payments.AsNoTracking()
            .Where(p => p.Order.CheckoutGroupId == anchor.CheckoutGroupId && p.PaymentStatus == PaymentStatus.Pending)
            .ToListAsync();
        if (payments.Count == 0) return;

        var transaction = $"SIM-{Guid.NewGuid():N}"[..20];
        await HandleCallbackAsync(new PaymobEvent(
            EventId: $"payment.succeeded:{transaction}", EventType: "payment.succeeded",
            Reference: $"{anchor.CheckoutGroupId:N}-sim", TransactionId: transaction,
            AmountCents: payments.Sum(p => PaymobCardService.ToCents(p.Amount)), Currency: payments[0].Currency));
    }

    private async Task RunAfterCommitAsync(AfterCommit after)
    {
        foreach (var refund in after.Refunds)
            await _refunds.RefundExtraAsync(refund.PaymentId, refund.TransactionId, refund.Amount, refund.Reason, refund.MarkPaymentRefunded);

        foreach (var notice in after.Notices)
            await TryNotifyAsync(notice.UserId, notice.Type, notice.Title, notice.Message, notice.OrderId);

        foreach (var alert in after.Alerts)
        {
            try { await _audit.LogAsync(null, alert.Action, nameof(Payment), alert.PaymentId, alert.Details); }
            catch (Exception ex) { _log.LogError(ex, "Audit log failed for {Action}", alert.Action); }
        }
    }

    private async Task TryNotifyAsync(Guid userId, NotificationType type, string title, string message, Guid orderId)
    {
        try { await _notifications.NotifyAsync(userId, type, title, message, nameof(Order), orderId); }
        catch (Exception ex) { _log.LogError(ex, "Notification failed for order {Order}", orderId); }
    }

    private static (string First, string Last) SplitName(string full)
    {
        var parts = (full ?? "").Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch { 0 => ("NA", "NA"), 1 => (parts[0], "NA"), _ => (parts[0], parts[1]) };
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 };

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
