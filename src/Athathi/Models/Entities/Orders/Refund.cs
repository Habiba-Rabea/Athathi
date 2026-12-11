using Athathi.Models.Entities.Returns;
using Athathi.Models.Enums;

namespace Athathi.Models.Entities.Orders;

/// <summary>
/// Money returned to a customer.
/// </summary>
public class Refund
{
    public Guid Id { get; set; }
    public decimal Amount { get; set; }
    public RefundStatus RefundStatus { get; set; } = RefundStatus.Pending;
    public string? GatewayRefundReference { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }

    // Relationships
    public Guid ReturnRequestId { get; set; }
    public ReturnRequest ReturnRequest { get; set; } = null!;
}
