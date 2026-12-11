using Athathi.Models.Enums;

namespace Athathi.Models.Entities.Returns;

/// <summary>
/// One change of a return request's status.
/// </summary>
public class ReturnStatusHistory
{
    public Guid Id { get; set; }
    public ReturnStatus? OldStatus { get; set; }
    public ReturnStatus NewStatus { get; set; }
    public string? Notes { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    // Relationships
    public Guid ReturnRequestId { get; set; }
    public ReturnRequest ReturnRequest { get; set; } = null!;
}
