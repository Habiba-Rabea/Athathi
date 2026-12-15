using Athathi.Models.Entities.Identity;
using Athathi.Models.Entities.Returns;
using Athathi.Models.Entities.Shipping;
using Athathi.Models.Enums;

namespace Athathi.Models.Entities.Orders;

/// <summary>
/// One purchase. Keeps its own copy of the delivery address and the money totals.
/// </summary>
public class Order
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;   // Shown to the customer, unique
    public Guid CheckoutGroupId { get; set; }   // Orders created by the same checkout share this id
    public string RecipientName { get; set; } = string.Empty;
    public string RecipientPhone { get; set; } = string.Empty;
    public int? GovernorateId { get; set; }
    public string ShippingCity { get; set; } = string.Empty;
    public string ShippingArea { get; set; } = string.Empty;
    public string ShippingStreet { get; set; } = string.Empty;
    public string ShippingBuilding { get; set; } = string.Empty;
    public string? ShippingApartment { get; set; }
    public string? ShippingDetails { get; set; }
    public decimal ShippingCost { get; set; }
    public string Currency { get; set; } = "EGP";
    public OrderStatus OrderStatus { get; set; } = OrderStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PaidAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public DateTime? DeliveryConfirmedAt { get; set; }
    public string? DeliveryConfirmationType { get; set; }   // Temporary string: the plan has no enum for this yet.
    public DateTime? ReturnWindowEndsAt { get; set; }   // Derived: set from DeliveredAt plus the return period
    public DateTime? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public decimal Subtotal => Items.Sum(i => i.LineTotal);   // Derived: needs Items loaded
    public decimal TotalAmount => Subtotal + ShippingCost;   // Derived

    // Relationships
    public Guid CustomerId { get; set; }
    public ApplicationUser Customer { get; set; } = null!;
    public Guid VendorProfileId { get; set; }
    public VendorProfile VendorProfile { get; set; } = null!;
    public Governorate? Governorate { get; set; }
    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    public ICollection<OrderStatusHistory> StatusHistory { get; set; } = new List<OrderStatusHistory>();
    public Shipment? Shipment { get; set; }
    public Payment? Payment { get; set; }
    public ICollection<StockReservation> StockReservations { get; set; } = new List<StockReservation>();
    public ICollection<ReturnRequest> ReturnRequests { get; set; } = new List<ReturnRequest>();
}
