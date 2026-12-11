namespace Athathi.Models.Enums;

/// <summary>State of a temporary stock hold. Final values are confirmed per module.</summary>
public enum StockReservationStatus
{
    Active,
    Confirmed,
    Released,
    Expired,
}
