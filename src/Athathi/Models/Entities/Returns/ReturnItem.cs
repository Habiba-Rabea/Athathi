using Athathi.Models.Entities.Orders;

namespace Athathi.Models.Entities.Returns;

/// <summary>
/// One product (and quantity) inside a return request.
/// </summary>
public class ReturnItem
{
    public Guid Id { get; set; }
    public int Quantity { get; set; }
    public string? ConditionDescription { get; set; }

    // Relationships
    public Guid ReturnRequestId { get; set; }
    public ReturnRequest ReturnRequest { get; set; } = null!;
    public Guid OrderItemId { get; set; }
    public OrderItem OrderItem { get; set; } = null!;
}
