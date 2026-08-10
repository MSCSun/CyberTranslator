using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface IAssistantStore
{
    Task<List<AssistantSessionEntity>> ListSessionsAsync(Guid userId, CancellationToken ct);
    Task<AssistantSessionEntity?> GetSessionAsync(Guid userId, Guid sessionId, CancellationToken ct);
    Task<AssistantSessionEntity> CreateSessionAsync(Guid userId, string? title, CancellationToken ct);
    Task<bool> DeleteSessionAsync(Guid userId, Guid sessionId, CancellationToken ct);
    Task UpdateSessionAsync(AssistantSessionEntity session, CancellationToken ct);
    Task<List<AssistantMessageEntity>> ListMessagesAsync(Guid sessionId, int limit, CancellationToken ct);
    Task<AssistantMessageEntity> AddMessageAsync(Guid sessionId, string role, string content, CancellationToken ct);
}
