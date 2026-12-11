using Athathi.Data;
using Athathi.Models.Entities.Communication;
using Athathi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Athathi.Services.Implementations;

// Conversations between customers and vendors. A user may only read or write the conversations they belong to.
public class ChatService : IChatService
{
    private readonly ApplicationDbContext _db;
    public ChatService(ApplicationDbContext db) => _db = db;

    public async Task<Guid> StartAsync(Guid customerId, Guid vendorProfileId, Guid? productId = null, Guid? customRequestId = null)
    {
        if (!await _db.VendorProfiles.AnyAsync(v => v.Id == vendorProfileId))
            throw new InvalidOperationException("Store not found.");

        var existing = await _db.Conversations.FirstOrDefaultAsync(c =>
            c.CustomerId == customerId && c.VendorProfileId == vendorProfileId &&
            c.ProductId == productId && c.CustomRequestId == customRequestId);
        if (existing is not null) return existing.Id;

        var conversation = new Conversation
        {
            CustomerId = customerId,
            VendorProfileId = vendorProfileId,
            ProductId = productId,
            CustomRequestId = customRequestId
        };
        _db.Conversations.Add(conversation);
        await _db.SaveChangesAsync();
        return conversation.Id;
    }

    public async Task<Message> SendAsync(Guid conversationId, Guid senderId, string content)
    {
        if (string.IsNullOrWhiteSpace(content)) throw new InvalidOperationException("Write a message first.");
        if (content.Trim().Length > 2000) throw new InvalidOperationException("The message is too long (2000 characters maximum).");

        var conversation = await _db.Conversations.FirstOrDefaultAsync(c => c.Id == conversationId)
            ?? throw new InvalidOperationException("Conversation not found.");
        if (!await IsMemberAsync(conversation, senderId)) throw new InvalidOperationException("Conversation not found.");

        var message = new Message
        {
            ConversationId = conversationId,
            SenderId = senderId,
            Content = content.Trim(),
            SentAt = DateTime.UtcNow
        };
        _db.Messages.Add(message);
        conversation.LastMessageAt = message.SentAt;
        await _db.SaveChangesAsync();

        message.Sender = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == senderId);
        return message;
    }

    public async Task<IReadOnlyList<Message>> ListMessagesAsync(Guid conversationId, Guid userId)
    {
        var conversation = await _db.Conversations.AsNoTracking().FirstOrDefaultAsync(c => c.Id == conversationId);
        if (conversation is null || !await IsMemberAsync(conversation, userId))
            throw new InvalidOperationException("Conversation not found.");

        return await _db.Messages.AsNoTracking()
            .Include(m => m.Sender)
            .Include(m => m.Attachments)
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.SentAt)
            .ToListAsync();
    }

    public async Task MarkReadAsync(Guid conversationId, Guid userId)
    {
        var conversation = await _db.Conversations.FirstOrDefaultAsync(c => c.Id == conversationId);
        if (conversation is null || !await IsMemberAsync(conversation, userId)) return;

        var now = DateTime.UtcNow;
        var unread = await _db.Messages
            .Where(m => m.ConversationId == conversationId && m.SenderId != userId && m.ReadAt == null)
            .ToListAsync();
        foreach (var message in unread) message.ReadAt = now;
        if (unread.Count > 0) await _db.SaveChangesAsync();
    }

    public async Task<Conversation?> GetAsync(Guid conversationId, Guid userId)
    {
        var conversation = await _db.Conversations.AsNoTracking()
            .Include(c => c.Customer)
            .Include(c => c.VendorProfile)
            .Include(c => c.Product)
            .Include(c => c.CustomRequest)
            .FirstOrDefaultAsync(c => c.Id == conversationId);
        if (conversation is null || !await IsMemberAsync(conversation, userId)) return null;
        return conversation;
    }

    public async Task<IReadOnlyList<Conversation>> ListForUserAsync(Guid userId) =>
        await _db.Conversations.AsNoTracking()
            .Include(c => c.Customer)
            .Include(c => c.VendorProfile)
            .Include(c => c.Product)
            .Include(c => c.Messages)
            .Where(c => c.CustomerId == userId || c.VendorProfile.UserId == userId)
            .OrderByDescending(c => c.LastMessageAt ?? c.CreatedAt)
            .ToListAsync();

    private async Task<bool> IsMemberAsync(Conversation conversation, Guid userId)
    {
        if (conversation.CustomerId == userId) return true;
        return await _db.VendorProfiles.AnyAsync(v => v.Id == conversation.VendorProfileId && v.UserId == userId);
    }
}
