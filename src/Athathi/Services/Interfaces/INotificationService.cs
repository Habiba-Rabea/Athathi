using Athathi.Models.Entities.System;
using Athathi.Models.Enums;

namespace Athathi.Services.Interfaces;

// Notifications are created by the other services (not by controllers), for example when a vendor is approved.
public interface INotificationService
{
    Task NotifyAsync(Guid userId, NotificationType type, string title, string message, string? relatedEntityType = null, Guid? relatedEntityId = null);
    Task<IReadOnlyList<Notification>> ListAsync(Guid userId, int take = 50);
    Task<int> CountUnreadAsync(Guid userId);
    Task MarkReadAsync(Guid notificationId, Guid userId);
}
