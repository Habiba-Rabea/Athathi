using Athathi.Models.Entities.Orders;
using Athathi.Models.Enums;

namespace Athathi.Services.Interfaces;

/// <summary>Creating refunds and sending them back to the customer's card through Paymob.</summary>
public interface IRefundService
{
    Task<Guid> CreateAsync(Guid returnRequestId, decimal amount, string reason);

    /// <summary>
    /// Sends the refund to Paymob. Returns the resulting status: Completed, Failed, or Processing when the outcome is
    /// not known yet (timeout / answer pending). A Processing refund is NEVER sent a second time automatically,
    /// because Paymob refunds are not idempotent and the customer could be refunded twice.
    /// </summary>
    Task<RefundStatus> ProcessAsync(Guid refundId);

    Task<IReadOnlyList<Refund>> ListAsync(Guid returnRequestId);

    /// <summary>A verified Paymob refund callback. Returns false when it does not belong to a refund we created.</summary>
    Task<bool> ApplyGatewayCallbackAsync(string refundTransactionId, string? parentTransactionId, long amountCents, bool success);

    /// <summary>
    /// Gives money back that has no Return Request: a payment that arrived after the pieces were gone, or a duplicate charge.
    /// Never throws. Returns true when Paymob accepted the refund.
    /// </summary>
    Task<bool> RefundExtraAsync(Guid paymentId, string transactionId, decimal amount, string reason, bool markPaymentRefunded);
}
