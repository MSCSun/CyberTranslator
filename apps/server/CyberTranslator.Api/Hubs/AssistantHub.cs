using System.Security.Claims;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CyberTranslator.Api.Hubs;

[Authorize]
public sealed class AssistantHub : Hub
{
    private readonly IAssistantService _assistant;

    public AssistantHub(IAssistantService assistant)
    {
        _assistant = assistant;
    }

    public async Task SendMessage(SendAssistantMessageRequest request)
    {
        var userId = GetUserId();
        await Clients.Caller.SendAsync("AssistantStarted", new
        {
            sessionId = request.SessionId,
            at = DateTimeOffset.UtcNow
        }, Context.ConnectionAborted);

        try
        {
            await foreach (var chunk in _assistant.StreamReplyAsync(
                               userId,
                               request.SessionId,
                               request.Content,
                               Context.ConnectionAborted))
            {
                await Clients.Caller.SendAsync(
                    "AssistantChunk",
                    new { sessionId = request.SessionId, text = chunk },
                    Context.ConnectionAborted);
            }

            await Clients.Caller.SendAsync("AssistantCompleted", new
            {
                sessionId = request.SessionId,
                at = DateTimeOffset.UtcNow
            }, Context.ConnectionAborted);
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("AssistantFailed", new
            {
                sessionId = request.SessionId,
                message = ex.Message
            }, CancellationToken.None);
        }
    }

    private Guid GetUserId()
    {
        var value = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
    }
}
