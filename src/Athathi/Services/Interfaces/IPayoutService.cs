using Athathi.Models.Entities.Orders;

namespace Athathi.Services.Interfaces;

// Creates and adjusts what the platform owes each vendor, then moves it through approval and payment.
public interface IPayoutService
{
    // Builds the payout for one order when every condition is met; returns null when it is not due yet
    // (or when a payout already exists).
    Task<VendorPayout?> TryGenerateAsync(Guid orderId, CancellationToken cancellationToken = default);

    // Scans the orders whose return window has ended and creates their missing payouts.
    Task<int> GenerateDueAsync(CancellationToken cancellationToken = default);

    // Called after a refund is completed. Recalculates a Pending/Approved payout, cancels it when everything
    // was returned, and only raises a critical alert when the money was already paid out.
    Task RecalculateAfterRefundAsync(Guid orderId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VendorPayout>> ListForAdminAsync();
    Task ApproveAsync(Guid payoutId, Guid adminUserId);
    Task MarkPaidAsync(Guid payoutId, Guid adminUserId, string reference);
}
