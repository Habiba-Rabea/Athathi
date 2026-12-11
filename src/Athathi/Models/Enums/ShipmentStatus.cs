namespace Athathi.Models.Enums;

/// <summary>Where a shipment is. Final values are confirmed per module.</summary>
public enum ShipmentStatus
{
    Preparing,
    Shipped,
    InTransit,
    Delivered,
    Failed,
}
