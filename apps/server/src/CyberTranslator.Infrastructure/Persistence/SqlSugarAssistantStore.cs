using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarAssistantStore : IAssistantStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarAssistantStore(ISqlSugarClient db)
    {
        _db = db;
    }

    public async Task<List<AssistantSessionEntity>> ListSessionsAsync(Guid userId, CancellationToken ct)
    {
        return await _db.Queryable<AssistantSessionEntity>()
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.UpdatedAt ?? x.CreatedAt, OrderByType.Desc)
            .ToListAsync(ct);
    }

    public async Task<AssistantSessionEntity?> GetSessionAsync(Guid userId, Guid sessionId, CancellationToken ct)
    {
        var items = await _db.Queryable<AssistantSessionEntity>()
            .Where(x => x.Id == sessionId && x.UserId == userId)
            .Take(1)
            .ToListAsync(ct);
        return items.FirstOrDefault();
    }

    public async Task<AssistantSessionEntity> CreateSessionAsync(Guid userId, string? title, CancellationToken ct)
    {
        var session = new AssistantSessionEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = string.IsNullOrWhiteSpace(title) ? "新会话" : title.Trim()[..Math.Min(title.Trim().Length, 200)],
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

        await _db.Deleteable<AssistantMessageEntity>().Where(x => x.SessionId == sessionId).ExecuteCommandAsync(ct);
        await _db.Deleteable<AssistantSessionEntity>().Where(x => x.Id == sessionId).ExecuteCommandAsync(ct);
        return true;
    }

    public async Task UpdateSessionAsync(AssistantSessionEntity session, CancellationToken ct)
    {
        session.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(session).WhereColumns(x => x.Id).ExecuteCommandAsync(ct);
    }

    public async Task<List<AssistantMessageEntity>> ListMessagesAsync(Guid sessionId, int limit, CancellationToken ct)
    {
        var take = Math.Clamp(limit, 1, 100);
        var items = await _db.Queryable<AssistantMessageEntity>()
            .Where(x => x.SessionId == sessionId)
            .OrderBy(x => x.CreatedAt, OrderByType.Desc)
            .Take(take)
            .ToListAsync(ct);
        items.Reverse();
        return items;
    }

    public async Task<AssistantMessageEntity> AddMessageAsync(
        Guid sessionId, string role, string content, CancellationToken ct)
    {
        var message = new AssistantMessageEntity
        {
            Id = Guid.NewGuid(),
            SessionId = sessionId,
            Role = role,
            Content = content,
            CreatedAt = DateTime.UtcNow
        };
        await _db.Insertable(message).ExecuteCommandAsync(ct);
        return message;
    }
}

