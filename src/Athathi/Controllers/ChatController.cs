using System.Security.Claims;
using Athathi.Models.ViewModels.Chat;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Athathi.Controllers;

// Conversations between customers and vendors: the list, one conversation, and starting a new one.
[Authorize]
public class ChatController : Controller
{
    private readonly IChatService _chat;
    private readonly IVendorService _vendors;

    public ChatController(IChatService chat, IVendorService vendors) { _chat = chat; _vendors = vendors; }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index()
    {
        var conversations = await _chat.ListForUserAsync(CurrentUserId);
        return View(conversations);
    }

    public async Task<IActionResult> Conversation(Guid id)
    {
        var conversation = await _chat.GetAsync(id, CurrentUserId);
        if (conversation is null) return NotFound();

        var messages = await _chat.ListMessagesAsync(id, CurrentUserId);
        await _chat.MarkReadAsync(id, CurrentUserId);

        return View(new ChatConversationViewModel
        {
            Conversation = conversation,
            Messages = messages,
            CurrentUserId = CurrentUserId
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(Guid vendorProfileId, Guid? productId)
    {
        var id = await _chat.StartAsync(CurrentUserId, vendorProfileId, productId);
        return RedirectToAction(nameof(Conversation), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(Guid id, string content)
    {
        try
        {
            await _chat.SendAsync(id, CurrentUserId, content);
            return RedirectToAction(nameof(Conversation), new { id });
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    // Used by the page when the browser can't open the SignalR connection.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SendJson(Guid id, string content)
    {
        try
        {
            var message = await _chat.SendAsync(id, CurrentUserId, content);
            return Json(new
            {
                id = message.Id,
                senderId = message.SenderId,
                senderName = message.Sender.FullName,
                content = message.Content,
                sentAt = message.SentAt
            });
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    // Polling fallback: the newest messages of one conversation.
    [HttpGet]
    public async Task<IActionResult> Messages(Guid id)
    {
        try
        {
            var messages = await _chat.ListMessagesAsync(id, CurrentUserId);
            return Json(messages.Select(m => new
            {
                id = m.Id,
                senderId = m.SenderId,
                senderName = m.Sender.FullName,
                content = m.Content,
                sentAt = m.SentAt
            }));
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }
}
