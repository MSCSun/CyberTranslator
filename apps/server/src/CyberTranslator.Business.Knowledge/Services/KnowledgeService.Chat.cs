using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Business.Knowledge.Abstractions;
using System.Text.Json;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Business.Knowledge.Models;

namespace CyberTranslator.Business.Knowledge.Services;

public sealed partial class KnowledgeService
{
    private static readonly JsonSerializerOptions ChatJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task<IReadOnlyList<KnowledgeChatSessionItem>> ListChatSessionsAsync(
        Guid userId, Guid spaceId, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        var list = await _chatStore.ListSessionsAsync(userId, spaceId, ct);
        return list.Select(MapChatSession).ToList();
    }

    public async Task<KnowledgeChatSessionItem> CreateChatSessionAsync(
        Guid userId, CreateKnowledgeChatSessionRequest request, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, request.SpaceId, ct);
        var session = await _chatStore.CreateSessionAsync(userId, request.SpaceId, request.Title, ct);
        return MapChatSession(session);
    }

    public async Task<KnowledgeChatSessionItem?> UpdateChatSessionAsync(
        Guid userId, Guid sessionId, UpdateKnowledgeChatSessionRequest request, CancellationToken ct)
    {
        var session = await _chatStore.GetSessionAsync(userId, sessionId, ct);
        if (session is null) return null;
        var title = (request.Title ?? "").Trim();
        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidOperationException("会话标题不能为空。");
        session.Title = title[..Math.Min(title.Length, 200)];
        await _chatStore.UpdateSessionAsync(session, ct);
        return MapChatSession(session);
    }

    public async Task<bool> DeleteChatSessionAsync(Guid userId, Guid sessionId, CancellationToken ct) =>
        await _chatStore.DeleteSessionAsync(userId, sessionId, ct);

    public async Task<IReadOnlyList<KnowledgeChatMessageItem>> ListChatMessagesAsync(
        Guid userId, Guid sessionId, CancellationToken ct)
    {
        var session = await _chatStore.GetSessionAsync(userId, sessionId, ct)
                      ?? throw new InvalidOperationException("会话不存在。");
        _ = session;
        var messages = await _chatStore.ListMessagesAsync(sessionId, 100, ct);
        return messages.Select(MapChatMessage).ToList();
    }

    private async Task<(KnowledgeChatSessionEntity? Session, IReadOnlyList<KnowledgeChatTurn> History)>
        PrepareChatContextAsync(Guid userId, KnowledgeAskRequest request, CancellationToken ct)
    {
        if (request.SessionId is not Guid sid || sid == Guid.Empty)
            return (null, NormalizeAskHistory(request.History));

        var session = await _chatStore.GetSessionAsync(userId, sid, ct)
                      ?? throw new InvalidOperationException("会话不存在。");
        if (session.SpaceId != request.SpaceId)
            throw new InvalidOperationException("会话不属于当前知识空间。");

        var stored = await _chatStore.ListMessagesAsync(sid, 12, ct);
        var history = stored
            .Where(m => m.Role is "user" or "assistant" && !string.IsNullOrWhiteSpace(m.Content))
            .Select(m => new KnowledgeChatTurn(m.Role, m.Content))
            .ToList();

        // 若库中尚无消息，回退到客户端带来的 history
        if (history.Count == 0)
            history = NormalizeAskHistory(request.History).ToList();

        return (session, history);
    }

    private async Task PersistAskTurnAsync(
        KnowledgeChatSessionEntity session,
        string question,
        string mode,
        string answer,
        IReadOnlyList<KnowledgeAskCitation> citations,
        IReadOnlyList<KnowledgeAskStep>? steps,
        string? thinking,
        string? answerModel,
        IReadOnlyList<KnowledgeEntityItem>? graphEntities,
        CancellationToken ct)
    {
        await _chatStore.AddMessageAsync(
            session.Id, "user", question, mode, null, null, null, null, null, ct);

        await _chatStore.AddMessageAsync(
            session.Id,
            "assistant",
            answer ?? "",
            mode,
            citations.Count > 0 ? JsonSerializer.Serialize(citations, ChatJson) : null,
            steps is { Count: > 0 } ? JsonSerializer.Serialize(steps, ChatJson) : null,
            thinking,
            answerModel,
            graphEntities is { Count: > 0 } ? JsonSerializer.Serialize(graphEntities, ChatJson) : null,
            ct);

        // 首轮用问题自动命名
        if (string.Equals(session.Title, "新会话", StringComparison.Ordinal))
        {
            var title = question.Trim();
            if (title.Length > 40) title = title[..40] + "…";
            if (!string.IsNullOrWhiteSpace(title))
            {
                session.Title = title;
                await _chatStore.UpdateSessionAsync(session, ct);
                return;
            }
        }

        await _chatStore.UpdateSessionAsync(session, ct);
    }

    private static KnowledgeChatSessionItem MapChatSession(KnowledgeChatSessionEntity s) =>
        new(s.Id, s.SpaceId, s.Title, s.CreatedAt, s.UpdatedAt);

    private static KnowledgeChatMessageItem MapChatMessage(KnowledgeChatMessageEntity m) =>
        new(
            m.Id,
            m.SessionId,
            m.Role,
            m.Content,
            m.Mode,
            DeserializeOrNull<List<KnowledgeAskCitation>>(m.CitationsJson),
            DeserializeOrNull<List<KnowledgeAskStep>>(m.StepsJson),
            m.Thinking,
            m.AnswerModel,
            DeserializeOrNull<List<KnowledgeEntityItem>>(m.GraphEntitiesJson),
            m.CreatedAt);

    private static T? DeserializeOrNull<T>(string? json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(json, ChatJson);
        }
        catch
        {
            return null;
        }
    }
}
