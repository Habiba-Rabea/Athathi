using Athathi.Models.Entities.Communication;

namespace Athathi.Services.Interfaces;

// Conversations between customers and vendors.
public interface IChatService
{
    // Starts (or reuses) the conversation between this customer and this vendor, optionally about a product or request.
    Task<Guid> StartAsync(Guid customerId, Guid vendorProfileId, Guid? productId = null, Guid? customRequestId = null);

    // Returns the saved message (with its sender), or throws when the sender is not part of the conversation.
    Task<Message> SendAsync(Guid conversationId, Guid senderId, string content);

    Task<IReadOnlyList<Message>> ListMessagesAsync(Guid conversationId, Guid userId);
    Task MarkReadAsync(Guid conversationId, Guid userId);
    Task<Conversation?> GetAsync(Guid conversationId, Guid userId);
    Task<IReadOnlyList<Conversation>> ListForUserAsync(Guid userId);
}
