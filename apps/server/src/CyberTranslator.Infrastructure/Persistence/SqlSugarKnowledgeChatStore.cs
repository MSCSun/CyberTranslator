using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Infrastructure.Abstractions;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarKnowledgeChatStore : IKnowledgeChatStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarKnowledgeChatStore(ISqlSugarClient db) => _db = db;

    public async Task<List<KnowledgeChatSessionEntity>> ListSessionsAsync(
        Guid userId, Guid spaceId, CancellationToken ct)
    {
        return await _db.Queryable<KnowledgeChatSessionEntity>()
            .Where(x => x.UserId == userId && x.SpaceId == spaceId)
            .OrderBy(x => x.UpdatedAt ?? x.CreatedAt, OrderByType.Desc)
            .ToListAsync(ct);
    }

    public async Task<KnowledgeChatSessionEntity?> GetSessionAsync(
        Guid userId, Guid sessionId, CancellationToken ct)
    {
        var items = await _db.Queryable<KnowledgeChatSessionEntity>()
            .Where(x => x.Id == sessionId && x.UserId == userId)
            .Take(1)
            .ToListAsync(ct);
        return items.FirstOrDefault();
    }

    public async Task<KnowledgeChatSessionEntity> CreateSessionAsync(
        Guid userId, Guid spaceId, string? title, CancellationToken ct)
    {
        var trimmed = (title ?? "").Trim();
        var session = new KnowledgeChatSessionEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SpaceId = spaceId,
            Title = string.IsNullOrWhiteSpace(trimmed)
                ? "新会话"
                : trimmed[..Math.Min(trimmed.Length, 200)],
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await _db.Insertable(session).ExecuteCommandAsync(ct);
        return session;
    }

    public async Task<bool> DeleteSessionAsync(Guid userId, Guid sessionId, CancellationToken ct)
    {
        var session = await GetSessionAsync(userId, sessionId, ct);
        if (session is null) return false;

        await _db.Deleteable<KnowledgeChatMessageEntity>()
            .Where(x => x.SessionId == sessionId)
            .ExecuteCommandAsync(ct);
        await _db.Deleteable<KnowledgeChatSessionEntity>()
            .Where(x => x.Id == sessionId)
            .ExecuteCommandAsync(ct);
        return true;
    }

    public async Task UpdateSessionAsync(KnowledgeChatSessionEntity session, CancellationToken ct)
    {
        session.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(session).WhereColumns(x => x.Id).ExecuteCommandAsync(ct);
    }

    public async Task<List<KnowledgeChatMessageEntity>> ListMessagesAsync(
        Guid sessionId, int limit, CancellationToken ct)
    {
        var take = Math.Clamp(limit, 1, 200);
        var items = await _db.Queryable<KnowledgeChatMessageEntity>()
            .Where(x => x.SessionId == sessionId)
            .OrderBy(x => x.CreatedAt, OrderByType.Desc)
            .Take(take)
            .ToListAsync(ct);
        items.Reverse();
        return items;
    }

    public async Task<KnowledgeChatMessageEntity> AddMessageAsync(
        Guid sessionId,
        string role,
        string content,
        string? mode,
        string? citationsJson,
        string? stepsJson,
        string? thinking,
        string? answerModel,
        string? graphEntitiesJson,
        CancellationToken ct)
    {
        var message = new KnowledgeChatMessageEntity
        {
            Id = Guid.NewGuid(),
            SessionId = sessionId,
            Role = role,
            Content = content ?? "",
            Mode = mode,
            CitationsJson = citationsJson,
            StepsJson = stepsJson,
            Thinking = thinking,
            AnswerModel = answerModel,
            GraphEntitiesJson = graphEntitiesJson,
            CreatedAt = DateTime.UtcNow
        };
        await _db.Insertable(message).ExecuteCommandAsync(ct);
        return message;
    }
}

