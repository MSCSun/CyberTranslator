using System.Security.Claims;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CyberTranslator.Api.Hubs;

[Authorize]
public sealed class TranslationHub : Hub
{
    private readonly ITranslationService _translationService;

    public TranslationHub(ITranslationService translationService)
    {
        _translationService = translationService;
    }

    public async Task StartTranslation(TranslateRequest request)
    {
        var userId = GetUserId();
        await Clients.Caller.SendAsync("TranslationStarted", new { at = DateTimeOffset.UtcNow });

        try
        {
            await foreach (var chunk in _translationService.TranslateStreamAsync(userId, request, Context.ConnectionAborted))
            {
                await Clients.Caller.SendAsync("TranslationChunk", new TranslationChunk(chunk, false), Context.ConnectionAborted);
            }

            await Clients.Caller.SendAsync("TranslationCompleted", new { at = DateTimeOffset.UtcNow }, Context.ConnectionAborted);
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("TranslationFailed", new { message = ex.Message }, CancellationToken.None);
        }
    }

    private Guid GetUserId()
    {
        var value = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
    }
}
