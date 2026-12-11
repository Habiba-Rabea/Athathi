using Athathi.Data;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Entities.Returns;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

// The return flow. Every step is written to the request's history and is announced by a notification.
public class ReturnService : IReturnService
{
    private readonly ApplicationDbContext _db;
    private readonly INotificationService _notifications;
    private readonly IRefundService _refunds;
    private readonly IAuditLogService _audit;
    public ReturnService(ApplicationDbContext db, INotificationService notifications, IRefundService refunds, IAuditLogService audit)
    { _db = db; _notifications = notifications; _refunds = refunds; _audit = audit; }

    public Task<ReturnRequest?> GetAsync(Guid id) =>
        _db.ReturnRequests.AsNoTracking()
            .Include(r => r.Order).ThenInclude(o => o.Customer)
            .Include(r => r.Order).ThenInclude(o => o.VendorProfile)
            .Include(r => r.Items).ThenInclude(i => i.OrderItem)
            .Include(r => r.Images)
            .Include(r => r.StatusHistory)
            .Include(r => r.Refunds)
            .FirstOrDefaultAsync(r => r.Id == id);

    public async Task<IReadOnlyList<ReturnRequest>> ListForCustomerAsync(Guid customerId) =>
        await BaseQuery().Where(r => r.Order.CustomerId == customerId).OrderByDescending(r => r.RequestedAt).ToListAsync();

    public async Task<IReadOnlyList<ReturnRequest>> ListForVendorAsync(Guid vendorProfileId) =>
        await BaseQuery().Where(r => r.Order.VendorProfileId == vendorProfileId).OrderByDescending(r => r.RequestedAt).ToListAsync();

    public async Task<IReadOnlyList<ReturnRequest>> ListForAdminAsync() =>
        await BaseQuery().OrderByDescending(r => r.RequestedAt).ToListAsync();

    public async Task<(bool Ok, string? Error)> RequestAsync(Guid customerId, Guid orderId, string reason, string description,
        IReadOnlyList<(Guid OrderItemId, int Quantity)> items, IReadOnlyList<string>? imageUrls = null)
    {
        var order = await _db.Orders.Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.CustomerId == customerId);
        if (order is null) return (false, "Order not found.");
        if (order.OrderStatus is not (OrderStatus.Delivered or OrderStatus.PartiallyRefunded))
            return (false, "You can ask to return a delivered order only.");
        if (order.ReturnWindowEndsAt is { } endsAt && endsAt < DateTime.UtcNow)
            return (false, "The return window of this order has closed.");
        if (string.IsNullOrWhiteSpace(reason)) return (false, "Choose a reason for the return.");
        if (string.IsNullOrWhiteSpace(description)) return (false, "Describe the problem briefly.");
        if (items.Count == 0) return (false, "Choose at least one piece to return.");

        // Only one open request per order.
        if (await _db.ReturnRequests.AnyAsync(r => r.OrderId == orderId &&
                (r.Status == ReturnStatus.Pending || r.Status == ReturnStatus.UnderReview || r.Status == ReturnStatus.Approved)))
            return (false, "This order already has an open return request.");

        var request = new ReturnRequest
        {
            OrderId = orderId,
            Reason = reason.Trim(),
            Description = description.Trim(),
            Status = ReturnStatus.Pending
        };

        var refundedQuantities = await _db.ReturnItems
            .Where(i => i.ReturnRequest.OrderId == orderId &&
                i.ReturnRequest.Refunds.Any(f => f.RefundStatus == RefundStatus.Completed))
            .GroupBy(i => i.OrderItemId)
            .Select(g => new { OrderItemId = g.Key, Quantity = g.Sum(i => i.Quantity) })
            .ToDictionaryAsync(x => x.OrderItemId, x => x.Quantity);

        foreach (var (orderItemId, quantity) in items)
        {
            var orderItem = order.Items.FirstOrDefault(i => i.Id == orderItemId);
            if (orderItem is null) return (false, "One of the chosen pieces does not belong to this order.");

            var available = orderItem.Quantity - refundedQuantities.GetValueOrDefault(orderItemId);
            if (quantity < 1 || quantity > available)
                return (false, available <= 0
                    ? $"'{orderItem.ProductNameSnapshot}' was already returned."
                    : $"You can return up to {available} of '{orderItem.ProductNameSnapshot}'.");

            request.Items.Add(new ReturnItem { OrderItemId = orderItemId, Quantity = quantity });
        }

        if (imageUrls is not null)
            foreach (var url in imageUrls.Where(u => !string.IsNullOrWhiteSpace(u)))
                request.Images.Add(new ReturnImage { ImageUrl = url });

        request.StatusHistory.Add(new ReturnStatusHistory
        {
            NewStatus = ReturnStatus.Pending,
            Notes = "The customer asked to return these pieces.",
            ChangedAt = DateTime.UtcNow
        });

        _db.ReturnRequests.Add(request);
        await _db.SaveChangesAsync();

        var vendorUserId = await VendorUserIdAsync(order.VendorProfileId);
        if (vendorUserId != Guid.Empty)
            await _notifications.NotifyAsync(vendorUserId, NotificationType.ReturnUpdate,
                $"New return request on order {order.OrderNumber}",
                "A customer asked to return some pieces. Please review it.", nameof(ReturnRequest), request.Id);

        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> VendorRespondAsync(Guid returnRequestId, Guid vendorProfileId, string response, ReturnResolution? proposed)
    {
        var request = await _db.ReturnRequests.Include(r => r.Order)
            .Include(r => r.StatusHistory)
            .FirstOrDefaultAsync(r => r.Id == returnRequestId);
        if (request is null || request.Order.VendorProfileId != vendorProfileId) return (false, "Return request not found.");
        if (request.Status is not (ReturnStatus.Pending or ReturnStatus.UnderReview))
            return (false, "This request can't be answered any more.");
        if (string.IsNullOrWhiteSpace(response)) return (false, "Write an answer for the customer.");

        request.VendorResponse = response.Trim();
        request.VendorRespondedAt = DateTime.UtcNow;
        request.ProposedResolution = proposed;
        var newStatus = proposed is null ? ReturnStatus.Rejected : ReturnStatus.Approved;

        request.StatusHistory.Add(new ReturnStatusHistory
        {
            OldStatus = request.Status,
            NewStatus = newStatus,
            Notes = proposed is null ? "The vendor rejected the return." : $"The vendor accepted it: {proposed}.",
            ChangedAt = DateTime.UtcNow
        });
        request.Status = newStatus;
        await _db.SaveChangesAsync();

        await _notifications.NotifyAsync(request.Order.CustomerId, NotificationType.ReturnUpdate,
            $"Return request: {newStatus}",
            proposed is null
                ? "The vendor rejected your return. You can take it to the admin."
                : $"The vendor accepted the return: {proposed}.",
            nameof(ReturnRequest), request.Id);

        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> EscalateAsync(Guid returnRequestId, Guid customerId)
    {
        var request = await _db.ReturnRequests.Include(r => r.Order)
            .Include(r => r.StatusHistory)
            .FirstOrDefaultAsync(r => r.Id == returnRequestId && r.Order.CustomerId == customerId);
        if (request is null) return (false, "Return request not found.");
        if (request.Status is ReturnStatus.Closed or ReturnStatus.Approved)
            return (false, "This request can't be escalated.");

        request.EscalatedAt = DateTime.UtcNow;
        request.StatusHistory.Add(new ReturnStatusHistory
        {
            OldStatus = request.Status,
            NewStatus = ReturnStatus.UnderReview,
            Notes = "The customer escalated the request to the admin.",
            ChangedAt = DateTime.UtcNow
        });
        request.Status = ReturnStatus.UnderReview;
        await _db.SaveChangesAsync();

        foreach (var adminId in await AdminUserIdsAsync())
            await _notifications.NotifyAsync(adminId, NotificationType.ReturnUpdate,
                "A return request needs your decision",
                $"Order {request.Order.OrderNumber} was escalated by the customer.", nameof(ReturnRequest), request.Id);

        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> AdminDecideAsync(Guid returnRequestId, Guid adminUserId, string decision, ReturnResolution? finalResolution)
    {
        var request = await _db.ReturnRequests.Include(r => r.Order)
            .Include(r => r.Items).ThenInclude(i => i.OrderItem)
            .Include(r => r.StatusHistory)
            .FirstOrDefaultAsync(r => r.Id == returnRequestId);
        if (request is null) return (false, "Return request not found.");
        if (request.Status == ReturnStatus.Closed) return (false, "This request is already closed.");
        if (string.IsNullOrWhiteSpace(decision)) return (false, "Write the decision.");

        var now = DateTime.UtcNow;
        request.AdminDecision = decision.Trim();
        request.FinalResolution = finalResolution;
        var newStatus = finalResolution is null ? ReturnStatus.Rejected : ReturnStatus.Approved;

        request.StatusHistory.Add(new ReturnStatusHistory
        {
            OldStatus = request.Status,
            NewStatus = newStatus,
            Notes = finalResolution is null ? "The admin rejected the return." : $"The admin decided: {finalResolution}.",
            ChangedAt = now
        });
        request.Status = newStatus;
        await _db.SaveChangesAsync();

        await _audit.LogAsync(adminUserId, "Decided", nameof(ReturnRequest), request.Id,
            $"Decision: {decision} - resolution: {finalResolution?.ToString() ?? "Rejected"}");

        if (finalResolution == ReturnResolution.Refund)
        {
            // Deciding again (after a failed refund) re-uses the same refund: the customer is never refunded twice.
            var previous = await _refunds.ListAsync(request.Id);
            var inFlight = previous.FirstOrDefault(r => r.RefundStatus is RefundStatus.Completed or RefundStatus.Processing);
            RefundStatus refundStatus;
            if (inFlight is not null) refundStatus = inFlight.RefundStatus;
            else
            {
                var amount = request.Items.Sum(i => i.OrderItem.UnitPrice * i.Quantity);
                var refundId = previous.FirstOrDefault(r => r.RefundStatus == RefundStatus.Failed)?.Id
                    ?? await _refunds.CreateAsync(request.Id, amount, $"Refund for order {request.Order.OrderNumber}");
                refundStatus = await _refunds.ProcessAsync(refundId);
            }

            if (refundStatus == RefundStatus.Completed)
            {
                // The money went back and quantities are now counted by the payout calculation: close the request
                // so it no longer blocks the vendor's payout.
                request.StatusHistory.Add(new ReturnStatusHistory
                {
                    OldStatus = ReturnStatus.Approved,
                    NewStatus = ReturnStatus.Closed,
                    Notes = "The refund was completed and the request was closed.",
                    ChangedAt = DateTime.UtcNow
                });
                request.Status = ReturnStatus.Closed;
                request.ClosedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
            }
            else
            {
                // Failed or not confirmed yet: the request stays Approved so the decision can be repeated or the
                // refund callback can finish it. Nothing is paid out to the vendor meanwhile.
                request.StatusHistory.Add(new ReturnStatusHistory
                {
                    OldStatus = ReturnStatus.Approved,
                    NewStatus = ReturnStatus.Approved,
                    Notes = refundStatus == RefundStatus.Processing
                        ? "The refund was sent and is waiting for the payment provider."
                        : "The refund failed. Decide again to retry it.",
                    ChangedAt = DateTime.UtcNow
                });
                await _db.SaveChangesAsync();
            }
        }

        await _notifications.NotifyAsync(request.Order.CustomerId, NotificationType.ReturnUpdate,
            $"Return request: {newStatus}",
            finalResolution is null
                ? "The admin rejected your return request."
                : $"The admin decided: {finalResolution}.",
            nameof(ReturnRequest), request.Id);

        var vendorUserId = await VendorUserIdAsync(request.Order.VendorProfileId);
        if (vendorUserId != Guid.Empty)
            await _notifications.NotifyAsync(vendorUserId, NotificationType.ReturnUpdate,
                $"Return request on order {request.Order.OrderNumber}: {newStatus}",
                decision.Trim(), nameof(ReturnRequest), request.Id);

        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> CloseAsync(Guid returnRequestId)
    {
        var request = await _db.ReturnRequests.Include(r => r.StatusHistory)
            .FirstOrDefaultAsync(r => r.Id == returnRequestId);
        if (request is null) return (false, "Return request not found.");
        if (request.Status == ReturnStatus.Closed) return (true, null);

        var oldStatus = request.Status;
        request.Status = ReturnStatus.Closed;
        request.ClosedAt = DateTime.UtcNow;
        request.StatusHistory.Add(new ReturnStatusHistory
        {
            OldStatus = oldStatus,
            NewStatus = ReturnStatus.Closed,
            Notes = "The request was closed.",
            ChangedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return (true, null);
    }

    private IQueryable<ReturnRequest> BaseQuery() =>
        _db.ReturnRequests.AsNoTracking()
            .Include(r => r.Order).ThenInclude(o => o.Customer)
            .Include(r => r.Order).ThenInclude(o => o.VendorProfile)
            .Include(r => r.Items).ThenInclude(i => i.OrderItem)
            .Include(r => r.Refunds);

    private async Task<Guid> VendorUserIdAsync(Guid vendorProfileId)
    {
        var vendor = await _db.VendorProfiles.AsNoTracking().FirstOrDefaultAsync(v => v.Id == vendorProfileId);
        return vendor?.UserId ?? Guid.Empty;
    }

    private async Task<List<Guid>> AdminUserIdsAsync()
    {
        var adminRole = await _db.Roles.FirstOrDefaultAsync(r => r.Name == nameof(UserRole.Admin));
        if (adminRole is null) return new List<Guid>();
        return await _db.UserRoles.Where(ur => ur.RoleId == adminRole.Id).Select(ur => ur.UserId).ToListAsync();
    }
}
