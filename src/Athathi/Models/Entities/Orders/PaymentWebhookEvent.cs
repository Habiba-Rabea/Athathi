namespace Athathi.Models.Entities.Orders;

/// <summary>
/// A notification sent to us by the payment gateway.
/// </summary>
public class PaymentWebhookEvent
{
    public Guid Id { get; set; }
    public string GatewayEventId { get; set; } = string.Empty;   // Unique: lets us ignore a repeated event
    public string EventType { get; set; } = string.Empty;
    public string PayloadReference { get; set; } = string.Empty;
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }
    public string ProcessingStatus { get; set; } = "Pending";   // Temporary string: the plan has no enum for this yet.

    // Relationships
    public Guid PaymentId { get; set; }
    public Payment Payment { get; set; } = null!;
}
