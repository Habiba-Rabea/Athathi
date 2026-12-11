using Athathi.Models.Entities.Communication;

namespace Athathi.Models.ViewModels.Chat;

// One chat page: the conversation, its messages and who is reading it.
public class ChatConversationViewModel
{
    public Conversation Conversation { get; set; } = null!;
    public IReadOnlyList<Message> Messages { get; set; } = Array.Empty<Message>();
    public Guid CurrentUserId { get; set; }
}
