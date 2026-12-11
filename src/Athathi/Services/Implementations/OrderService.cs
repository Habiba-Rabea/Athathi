using Athathi.Data;
using Athathi.Integrations.Shipping;
using Athathi.Models.Entities.Orders;
using Athathi.Models.Enums;
using Athathi.Models.Entities.System;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

// Reading orders and moving them through their statuses.
// Every move is written to OrderStatusHistory, and the customer (or the vendor) gets a notification.
public class OrderService : IOrderService
{
    public const int DefaultReturnWindowDays = 14;

    private readonly ApplicationDbContext _db;
    private readonly INotificationService _notifications;
    private readonly IShippingProviderClient _shipping;
    private readonly IConfiguration _config;

    private readonly IRefundService _refunds;

    public OrderService(ApplicationDbContext db, INotificationService notifications,
        IShippingProviderClient shipping, IConfiguration config, IRefundService refunds)
    { _db = db; _notifications = notifications; _shipping = shipping; _config = config; _refunds = refunds; }

    public Task<Order?> GetAsync(Guid id) =>
        _db.Orders.AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.StatusHistory)
            .Include(o => o.Shipment)
            .Include(o => o.Payment)
            .Include(o => o.VendorProfile)
            .Include(o => o.Customer)
            .FirstOrDefaultAsync(o => o.Id == id);

    public async Task<IReadOnlyList<Order>> ListForCustomerAsync(Guid customerId) =>
        await BaseQuery().Where(o => o.CustomerId == customerId).OrderByDescending(o => o.CreatedAt).ToListAsync();

    public async Task<IReadOnlyList<Order>> ListForVendorAsync(Guid vendorProfileId) =>
        await BaseQuery().Where(o => o.VendorProfileId == vendorProfileId).OrderByDescending(o => o.CreatedAt).ToListAsync();

    public async Task<IReadOnlyList<Order>> ListForAdminAsync() =>
        await BaseQuery().OrderByDescending(o => o.CreatedAt).ToListAsync();

    public async Task<bool> BelongsToVendorAsync(Guid orderId, Guid vendorProfileId) =>
        await _db.Orders.AnyAsync(o => o.Id == orderId && o.VendorProfileId == vendorProfileId);

    public async Task ChangeStatusAsync(Guid orderId, OrderStatus newStatus, string? notes = null)
    {
        var order = await _db.Orders.Include(o => o.StatusHistory).Include(o => o.Payment)
            .FirstOrDefaultAsync(o => o.Id == orderId)
            ?? throw new InvalidOperationException("Order not found.");

        if (order.OrderStatus == newStatus) return;
        if (order.OrderStatus is OrderStatus.Delivered or OrderStatus.PartiallyRefunded or OrderStatus.Cancelled)
            throw new InvalidOperationException("A closed order can't change status any more.");

        var now = DateTime.UtcNow;
        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id, OldStatus = order.OrderStatus, NewStatus = newStatus,
            Notes = notes, ChangedAt = now
        });
        order.OrderStatus = newStatus;
        order.UpdatedAt = now;

        if (newStatus == OrderStatus.Delivered) MarkDelivered(order, now);
        Payment? paidPayment = null;
        if (newStatus == OrderStatus.Cancelled)
        {
            order.CancelledAt = now;
            order.CancellationReason = notes;
            await ReleaseActiveReservationsAsync(order.Id, now);
            // A paid order that is cancelled goes back to stock and the customer gets the money back on the card.
            if (order.Payment is { PaymentStatus: PaymentStatus.Successful, GatewayTransactionId: not null })
            {
                paidPayment = order.Payment;
                await ReturnConfirmedStockAsync(order.Id, now);
            }
        }

        await _db.SaveChangesAsync();
        if (paidPayment is not null)
            await _refunds.RefundExtraAsync(paidPayment.Id, paidPayment.GatewayTransactionId!, paidPayment.Amount,
                "Order cancelled", markPaymentRefunded: true);
        if (newStatus == OrderStatus.Delivered)
        {
            // The payout is created later, after the return window closes.
            var vendorUserId = await VendorUserIdAsync(order.VendorProfileId);
            if (vendorUserId != Guid.Empty)
                await _notifications.NotifyAsync(vendorUserId, NotificationType.OrderUpdate,
                    $"Order {order.OrderNumber} delivered",
                    "The order was delivered. Your payout will be created after the return window closes.",
                    nameof(Order), order.Id);
        }

        await _notifications.NotifyAsync(order.CustomerId, NotificationType.OrderUpdate,
            $"Order {order.OrderNumber}: {newStatus}", notes ?? $"The order status is now {newStatus}.",
            nameof(Order), order.Id);
    }

    public async Task ShipAsync(Guid orderId, string shippingCompany, string? trackingNumber)
    {
        var order = await _db.Orders.Include(o => o.Shipment).FirstOrDefaultAsync(o => o.Id == orderId)
            ?? throw new InvalidOperationException("Order not found.");
        if (order.OrderStatus is OrderStatus.Delivered or OrderStatus.PartiallyRefunded or OrderStatus.Cancelled)
            throw new InvalidOperationException("A closed order can't be shipped.");

        // When a courier API is configured and the vendor did not type a tracking number,
        // the shipment is created at the courier and its tracking number is stored here.
        if (_shipping.IsConfigured && string.IsNullOrWhiteSpace(trackingNumber))
        {
            var address = string.Join(", ", new[]
            {
                order.ShippingStreet, order.ShippingBuilding, order.ShippingArea,
                order.ShippingCity, order.ShippingDetails
            }.Where(part => !string.IsNullOrWhiteSpace(part)));

            var created = await _shipping.CreateShipmentAsync(
                order.RecipientName, order.RecipientPhone, address, order.OrderNumber);
            if (!created.Succeeded)
                throw new InvalidOperationException(created.Error ?? "The courier could not create the shipment.");

            trackingNumber = created.TrackingNumber;
            if (string.IsNullOrWhiteSpace(shippingCompany)) shippingCompany = _shipping.ProviderName;
        }

        var now = DateTime.UtcNow;
        if (order.Shipment is null)
        {
            order.Shipment = new Shipment { OrderId = order.Id, ShippingCompany = shippingCompany.Trim() };
            _db.Shipments.Add(order.Shipment);
        }
        order.Shipment.ShippingCompany = string.IsNullOrWhiteSpace(shippingCompany) ? order.Shipment.ShippingCompany : shippingCompany.Trim();
        order.Shipment.TrackingNumber = trackingNumber?.Trim();
        order.Shipment.ShippingStatus = ShipmentStatus.Shipped;
        order.Shipment.ShippedAt = now;

        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id, OldStatus = order.OrderStatus, NewStatus = OrderStatus.Shipped,
            Notes = $"Shipped by {order.Shipment.ShippingCompany}" + (string.IsNullOrWhiteSpace(trackingNumber) ? "" : $" (tracking {trackingNumber})"),
            ChangedAt = now
        });
        order.OrderStatus = OrderStatus.Shipped;
        order.UpdatedAt = now;
        await _db.SaveChangesAsync();

        await _notifications.NotifyAsync(order.CustomerId, NotificationType.OrderUpdate,
            $"Order {order.OrderNumber} is on its way",
            $"Shipped by {order.Shipment.ShippingCompany}." + (string.IsNullOrWhiteSpace(trackingNumber) ? "" : $" Tracking number: {trackingNumber}"),
            nameof(Order), order.Id);
    }

    public async Task ConfirmDeliveryAsync(Guid orderId, Guid customerId)
    {
        var order = await _db.Orders.Include(o => o.Shipment).Include(o => o.Payment)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.CustomerId == customerId)
            ?? throw new InvalidOperationException("Order not found.");

        if (order.OrderStatus is OrderStatus.Delivered or OrderStatus.PartiallyRefunded) return;   // already confirmed
        if (order.OrderStatus != OrderStatus.Shipped)
            throw new InvalidOperationException("You can confirm the delivery only after the order is shipped.");

        var now = DateTime.UtcNow;
        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id, OldStatus = order.OrderStatus, NewStatus = OrderStatus.Delivered,
            Notes = "Delivery confirmed by the customer", ChangedAt = now
        });
        order.OrderStatus = OrderStatus.Delivered;
        order.DeliveryConfirmedAt = now;
        order.DeliveryConfirmationType = "Customer";
        MarkDelivered(order, now);
        if (order.Shipment is not null)
        {
            order.Shipment.ShippingStatus = ShipmentStatus.Delivered;
            order.Shipment.DeliveredAt = now;
        }

        await _db.SaveChangesAsync();

        var vendorUserId = await VendorUserIdAsync(order.VendorProfileId);
        if (vendorUserId != Guid.Empty)
            await _notifications.NotifyAsync(vendorUserId, NotificationType.OrderUpdate,
                $"Order {order.OrderNumber} delivered",
                "The customer confirmed the delivery. Your payout will be created after the return window closes.",
                nameof(Order), order.Id);
    }

    public async Task<IReadOnlyList<VendorPayout>> ListPayoutsAsync(Guid vendorProfileId) =>
        await _db.VendorPayouts.AsNoTracking()
            .Include(p => p.Order)
            .Where(p => p.VendorProfileId == vendorProfileId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

    private IQueryable<Order> BaseQuery() =>
        _db.Orders.AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.VendorProfile)
            .Include(o => o.Customer)
            .Include(o => o.Payment);

    private void MarkDelivered(Order order, DateTime now)
    {
        order.DeliveredAt = now;
        var days = _config.GetValue("Platform:ReturnWindowDays", DefaultReturnWindowDays);
        order.ReturnWindowEndsAt = now.AddDays(days);
    }

    private async Task ReturnConfirmedStockAsync(Guid orderId, DateTime now)
    {
        var confirmed = await _db.StockReservations.Include(r => r.ProductVariant)
            .Where(r => r.OrderId == orderId && r.Status == StockReservationStatus.Confirmed).ToListAsync();
        foreach (var reservation in confirmed)
        {
            reservation.ProductVariant.StockQuantity += reservation.Quantity;
            reservation.Status = StockReservationStatus.Released;
            reservation.ReleasedAt = now;
        }
    }

    private async Task<Guid> VendorUserIdAsync(Guid vendorProfileId)
    {
        var vendor = await _db.VendorProfiles.AsNoTracking().FirstOrDefaultAsync(v => v.Id == vendorProfileId);
        return vendor?.UserId ?? Guid.Empty;
    }

    private async Task ReleaseActiveReservationsAsync(Guid orderId, DateTime now)
    {
        var reservations = await _db.StockReservations.Include(r => r.ProductVariant)
            .Where(r => r.OrderId == orderId && r.Status == StockReservationStatus.Active).ToListAsync();
        foreach (var reservation in reservations)
        {
            reservation.ProductVariant.StockQuantity += reservation.Quantity;
            reservation.Status = StockReservationStatus.Released;
            reservation.ReleasedAt = now;
        }
    }
}
