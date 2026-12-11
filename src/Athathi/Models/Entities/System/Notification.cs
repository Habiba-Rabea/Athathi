using Athathi.Models.Entities.Identity;
using Athathi.Models.Enums;

namespace Athathi.Models.Entities.System;

/// <summary>
/// A message the system sends to a user about something that happened.
/// </summary>
public class Notification
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public NotificationType NotificationType { get; set; }
    public string? RelatedEntityType { get; set; }   // Which kind of record this is about, for example Order
    public Guid? RelatedEntityId { get; set; }   // Which record, so a click can open it
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
    public bool IsRead => ReadAt.HasValue;   // Derived

    // Relationships
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
}
