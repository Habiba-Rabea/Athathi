using System.Security.Claims;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Athathi.Hubs;

// Real-time delivery of chat messages. The group name is the conversation id, and a user can join
// only the conversations they belong to (checked through ChatService).
[Authorize]
public class ChatHub : Hub
{
    private readonly IChatService _chat;
    public ChatHub(IChatService chat) => _chat = chat;

    private Guid CurrentUserId => Guid.Parse(Context.User!.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task JoinConversation(Guid conversationId)
    {
        var conversation = await _chat.GetAsync(conversationId, CurrentUserId);
        if (conversation is null) return;
        await Groups.AddToGroupAsync(Context.ConnectionId, conversationId.ToString());
    }

    public async Task SendMessage(Guid conversationId, string content)
    {
        var message = await _chat.SendAsync(conversationId, CurrentUserId, content);
        await Clients.Group(conversationId.ToString()).SendAsync("message", new
        {
            id = message.Id,
            senderId = message.SenderId,
            senderName = message.Sender.FullName,
            content = message.Content,
            sentAt = message.SentAt
        });
    }
}
