using Athathi.Models.Entities.Orders;
using Athathi.Models.Enums;

namespace Athathi.Models.Entities.Returns;

/// <summary>
/// A customer's request to send products back.
/// </summary>
public class ReturnRequest
{
    public Guid Id { get; set; }
    public string Reason { get; set; } = string.Empty;   // Temporary string: the plan has no enum for this yet.
    public string Description { get; set; } = string.Empty;
    public ReturnStatus Status { get; set; } = ReturnStatus.Pending;
    public string? VendorResponse { get; set; }
    public DateTime? VendorRespondedAt { get; set; }
    public ReturnResolution? ProposedResolution { get; set; }
    public string? AdminDecision { get; set; }
    public ReturnResolution? FinalResolution { get; set; }
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EscalatedAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    // Relationships
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public ICollection<ReturnItem> Items { get; set; } = new List<ReturnItem>();
    public ICollection<ReturnImage> Images { get; set; } = new List<ReturnImage>();
    public ICollection<ReturnStatusHistory> StatusHistory { get; set; } = new List<ReturnStatusHistory>();
    public ICollection<Refund> Refunds { get; set; } = new List<Refund>();
}
