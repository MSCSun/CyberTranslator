using CyberTranslator.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CyberTranslator.Api.Hubs;

[Authorize]
public sealed class KnowledgeHub : Hub
{
    private readonly IKnowledgeService _service;

    public KnowledgeHub(IKnowledgeService service) => _service = service;

    public async Task AskStream(KnowledgeAskRequest request)
    {
        var userId = GetUserId();
        await foreach (var payload in _service.AskStreamAsync(userId, request, Context.ConnectionAborted))
        {
            await Clients.Caller.SendAsync("AskChunk", payload, Context.ConnectionAborted);
        }
    }

    private Guid GetUserId()
    {
        var claim = Context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(claim, out var userId))
            throw new HubException("未登录。");
        return userId;
    }
}
