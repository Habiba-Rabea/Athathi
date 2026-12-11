using Athathi.Models.Enums;

namespace Athathi.Models.Entities.Orders;

/// <summary>
/// A payment attempt for an order.
/// </summary>
public class Payment
{
    public Guid Id { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EGP";
    public PaymentMethod PaymentMethod { get; set; }
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;
    public string IdempotencyKey { get; set; } = string.Empty;   // Stops the same payment being processed twice
    public string? GatewayTransactionId { get; set; }
    public string? GatewayReference { get; set; }
    public string? FailureReason { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Relationships
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public ICollection<PaymentWebhookEvent> WebhookEvents { get; set; } = new List<PaymentWebhookEvent>();
}
