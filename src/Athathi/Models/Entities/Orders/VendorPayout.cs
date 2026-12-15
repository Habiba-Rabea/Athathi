using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;

namespace Athathi.Models.Entities.Orders;

/// <summary>
/// What the platform owes a vendor for one order, after commission. Amounts are stored because a later
/// refund can change them while the payout is still Pending or Approved.
/// </summary>
public class VendorPayout
{
    public Guid Id { get; set; }
    public decimal GrossAmount { get; set; }        // Net items + shipping
    public decimal CommissionRate { get; set; }     // Effective weighted average, for display
    public decimal CommissionAmount { get; set; }   // Source of truth
    public decimal NetAmount { get; set; }          // Gross - commission
    public decimal ItemsSubtotal { get; set; }
    public decimal ShippingAmount { get; set; }
    public PayoutStatus Status { get; set; } = PayoutStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PaidOutAt { get; set; }
    public string? PayoutReference { get; set; }

    // Relationships
    public Guid VendorProfileId { get; set; }
    public VendorProfile VendorProfile { get; set; } = null!;
    // New payouts always carry an order. Old demo rows may predate this link, hence nullable.
    public Guid? OrderId { get; set; }
    public Order? Order { get; set; }
}
