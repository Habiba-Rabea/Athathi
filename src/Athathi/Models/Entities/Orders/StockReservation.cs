using Athathi.Models.Entities.Catalog;
using Athathi.Models.Enums;
using System.ComponentModel.DataAnnotations;

namespace Athathi.Models.Entities.Orders;

/// <summary>
/// A temporary hold on stock while a customer pays.
/// </summary>
public class StockReservation
{
    public Guid Id { get; set; }
    public int Quantity { get; set; }
    public DateTime ReservedAt { get; set; } = DateTime.UtcNow;
    public const int HoldMinutes = 15;
    public DateTime ExpiresAt => ReservedAt.AddMinutes(HoldMinutes);   // Derived
    public StockReservationStatus Status { get; set; } = StockReservationStatus.Active;
    public DateTime? ReleasedAt { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();   // Concurrency token

    // Relationships
    public Guid ProductVariantId { get; set; }
    public ProductVariant ProductVariant { get; set; } = null!;
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
}
