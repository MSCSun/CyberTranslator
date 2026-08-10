using CyberTranslator.Api.Models;
using Microsoft.AspNetCore.SignalR;

namespace CyberTranslator.Api.Services;

public sealed class HubSensitiveWordCheckReporter : ISensitiveWordCheckReporter
{
    private readonly IClientProxy _client;
    private readonly Guid _sessionId;

    public HubSensitiveWordCheckReporter(IClientProxy client, Guid sessionId)
    {
        _client = client;
        _sessionId = sessionId;
    }

    public Task OnChapterStartAsync(
        int index,
        int total,
        ChapterSensitiveWordResult chapterPlaceholder,
        CancellationToken ct)
        => _client.SendAsync("SensitiveCheckProgress", new
        {
            sessionId = _sessionId.ToString(),
            currentIndex = index,
            totalChapters = total,
            chapterNumber = chapterPlaceholder.ChapterNumber,
            chapterTitle = chapterPlaceholder.Title,
            phase = "开始校验"
        }, ct);

    public Task OnPhaseAsync(int chapterNumber, string phase, CancellationToken ct)
        => _client.SendAsync("SensitiveCheckProgress", new
        {
            sessionId = _sessionId.ToString(),
            chapterNumber,
            phase
        }, ct);

    public Task OnAiStreamAsync(string operation, string text, CancellationToken ct)
        => _client.SendAsync("AiStreamChunk", new AiStreamChunk(_sessionId, operation, text, false), ct);

    public Task OnAiStreamDoneAsync(string operation, CancellationToken ct)
        => _client.SendAsync("AiStreamChunk", new AiStreamChunk(_sessionId, operation, string.Empty, true), ct);

    public Task OnChapterDoneAsync(ChapterSensitiveWordResult chapter, CancellationToken ct)
        => _client.SendAsync("SensitiveChapterCompleted", new
        {
            sessionId = _sessionId.ToString(),
            chapter
        }, ct);
}
