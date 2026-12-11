namespace Athathi.Models.Enums;

/// <summary>Result of a payment attempt.</summary>
public enum PaymentStatus
{
    Pending,
    Successful,
    Failed,
    /// <summary>The payment window ended (or the customer left) before the card was charged.</summary>
    Cancelled,
    PartiallyRefunded,
    Refunded,
}
