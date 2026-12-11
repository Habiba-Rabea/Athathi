using System.Text.Json;

namespace Athathi.Integrations.Payments;

/// <summary>
/// The ONLY door to Paymob. Card payments only (no wallets, no cash).
/// It never touches the database: the business rules live in PaymentService / RefundService.
/// </summary>
public interface IPaymobCardService
{
    bool IsConfigured { get; }

    /// <summary>Registers the order at Paymob and returns the hosted card page (iframe) URL.</summary>
    Task<PaymobCardSession> CreateCardSessionAsync(PaymobCardSessionRequest request, CancellationToken ct = default);

    /// <summary>Refunds (fully or partly) a successful card transaction.</summary>
    Task<PaymobRefundResult> RefundAsync(long transactionId, decimal amount, CancellationToken ct = default);

    /// <summary>Checks the HMAC of a "transaction processed" callback. Returns null when it is not authentic.</summary>
    PaymobEvent? VerifyCallback(JsonElement body, string? hmac);
}

public record PaymobBillingData(
    string FirstName, string LastName, string Email, string Phone,
    string Street, string Building, string Apartment, string City);

public record PaymobCardSessionRequest(
    string MerchantOrderId, decimal Amount, string Currency, PaymobBillingData Billing, int ExpirationSeconds);

public record PaymobCardSession(string PaymobOrderId, string PaymentToken, string IframeUrl);

public record PaymobRefundResult(bool Succeeded, string? RefundTransactionId, string? Error, bool OutcomeUnknown);

/// <summary>Raised for provider problems. The Message is safe to show to a customer; details go to the log.</summary>
public class PaymobException(string message, bool outcomeUnknown = false, Exception? inner = null)
    : InvalidOperationException(message, inner)
{
    public bool OutcomeUnknown { get; } = outcomeUnknown;
}
