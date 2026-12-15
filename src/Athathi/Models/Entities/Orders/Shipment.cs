using Athathi.Models.Enums;

namespace Athathi.Models.Entities.Orders;

/// <summary>
/// Shipping details of an order.
/// </summary>
public class Shipment
{
    public Guid Id { get; set; }
    public string ShippingCompany { get; set; } = string.Empty;
    public string? TrackingNumber { get; set; }
    public string? DriverName { get; set; }
    public string? DriverPhone { get; set; }
   public decimal ShippingCost { get; set; }
    public int? EstimatedDaysSnapshot { get; set; }
    public ShipmentStatus ShippingStatus { get; set; } = ShipmentStatus.Preparing;
    public DateTime? ShippedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string? Notes { get; set; }

    // Relationships
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
}
