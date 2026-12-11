using Athathi.Data;
using Athathi.Models.Entities.System;
using Athathi.Models.Enums;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

public class NotificationService : INotificationService
{
    private readonly ApplicationDbContext _db;
    private readonly IEmailSender _email;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(ApplicationDbContext db, IEmailSender email, ILogger<NotificationService> logger)
    {
        _db = db;
        _email = email;
        _logger = logger;
    }

    public async Task NotifyAsync(Guid userId, NotificationType type, string title, string message, string? relatedEntityType = null, Guid? relatedEntityId = null)
    {
        _db.Notifications.Add(new Notification
        {
            UserId = userId, NotificationType = type, Title = title, Message = message,
            RelatedEntityType = relatedEntityType, RelatedEntityId = relatedEntityId
        });
        await _db.SaveChangesAsync();
        await TrySendEmailAsync(userId, title, message);
    }

    // Email mirrors the in-app notification. A broken SMTP server must never break the action
    // that produced the notification, so failures are logged and swallowed.
    private async Task TrySendEmailAsync(Guid userId, string title, string message)
    {
        if (!_email.IsConfigured) return;
        try
        {
            var to = await _db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync();
            // Seed/demo accounts hold .local addresses that would only bounce.
            if (string.IsNullOrWhiteSpace(to) || to.EndsWith(".local", StringComparison.OrdinalIgnoreCase)) return;
            await _email.SendAsync(to, title, message);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "The notification email for user {UserId} could not be sent.", userId);
        }
    }

    public async Task<IReadOnlyList<Notification>> ListAsync(Guid userId, int take = 50) =>
        await _db.Notifications.AsNoTracking().Where(n => n.UserId == userId).OrderByDescending(n => n.CreatedAt).Take(take).ToListAsync();

    public Task<int> CountUnreadAsync(Guid userId) =>
        _db.Notifications.CountAsync(n => n.UserId == userId && n.ReadAt == null);

    // The UserId check makes sure a user can only mark their own notifications.
    public async Task MarkReadAsync(Guid notificationId, Guid userId)
    {
        var notification = await _db.Notifications.FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId);
        if (notification is null || notification.ReadAt is not null) return;
        notification.ReadAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }
}
