using Athathi.Models.Enums;

namespace Athathi.Models.Entities.Orders;

/// <summary>
/// One change of an order's status, so we can show its journey.
/// </summary>
public class OrderStatusHistory
{
    public Guid Id { get; set; }
    public OrderStatus? OldStatus { get; set; }   // Empty for the first record
    public OrderStatus NewStatus { get; set; }
    public string? Notes { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    // Relationships
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
}
