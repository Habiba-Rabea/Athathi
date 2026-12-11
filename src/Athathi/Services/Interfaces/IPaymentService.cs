using Athathi.Integrations.Payments;
using Athathi.Models.ViewModels.Orders;

namespace Athathi.Services.Interfaces;

/// <summary>What happened to a Paymob callback.</summary>
public enum PaymentCallbackResult { Processed, Duplicate, Ignored, UnknownPayment, Rejected }

/// <summary>
/// Card payments through Paymob: opening the card page, applying Paymob's notifications to the orders
/// (exactly once), and cleaning up payments that were never completed.
/// </summary>
public interface IPaymentService
{
    /// <summary>The payment page for a checkout (all the orders created by the same checkout). Null if it is not the customer's.</summary>
    Task<PayPageViewModel?> GetPayPageAsync(Guid orderId, Guid customerId, bool placed, bool returned = false);

    /// <summary>
    /// Opens the card page for the WHOLE checkout (one charge, even with several vendors).
    /// Returns the Paymob iframe URL, or null when there is nothing left to pay.
    /// Throws InvalidOperationException (safe message) when the reservation ended or Paymob is unavailable.
    /// </summary>
    Task<string?> StartPaymentAsync(Guid orderId, Guid customerId);

    /// <summary>
    /// Applies a VERIFIED Paymob callback. Idempotent: the same event is applied once (PaymentWebhookEvent.GatewayEventId is unique).
    /// All effects (payment, order, stock, history) are saved in one transaction. Throws on a transient failure so Paymob retries.
    /// </summary>
    Task<PaymentCallbackResult> HandleCallbackAsync(PaymobEvent evt);

    /// <summary>Maps the merchant_order_id Paymob sends back to one order of that checkout (for the return redirect).</summary>
    Task<Guid?> FindOrderIdByMerchantOrderAsync(string? merchantOrderId);

    /// <summary>Cancels unpaid orders whose stock hold ended and puts the pieces back. Returns how many.</summary>
    Task<int> ExpireUnpaidOrdersAsync();

    /// <summary>Gives money back for payments that arrived but could not be fulfilled. Returns how many were refunded.</summary>
    Task<int> RefundUnfulfilledPaymentsAsync();

    /// <summary>Development helper (no Paymob keys only): marks a checkout as paid by sending a fake successful callback.</summary>
    Task SimulateSuccessAsync(Guid orderId, Guid customerId);
}
