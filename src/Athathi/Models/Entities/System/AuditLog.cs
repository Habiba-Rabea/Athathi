using Athathi.Models.Entities.Identity;

namespace Athathi.Models.Entities.System;

/// <summary>
/// A record of an important action: who did what, to which record, and when.
/// </summary>
public class AuditLog
{
    public Guid Id { get; set; }
    public string Action { get; set; } = string.Empty;   // Created, Updated, Deleted, Approved...
    public string EntityName { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string? Details { get; set; }   // Extra info, often JSON (old and new values)
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    // Relationships
    public Guid? UserId { get; set; }   // Who did it (empty for system actions)
    public ApplicationUser? User { get; set; }
}
