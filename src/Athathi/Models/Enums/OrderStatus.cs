namespace Athathi.Models.Enums;

/// <summary>Stages an order goes through. Final values are confirmed per module.</summary>
public enum OrderStatus
{
    Pending,
    Confirmed,
    Processing,
    Shipped,
    Delivered,
    PartiallyRefunded,
    Cancelled,
}
