using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface IKnowledgeChatStore
{
    Task<List<KnowledgeChatSessionEntity>> ListSessionsAsync(Guid userId, Guid spaceId, CancellationToken ct);
    Task<KnowledgeChatSessionEntity?> GetSessionAsync(Guid userId, Guid sessionId, CancellationToken ct);
    Task<KnowledgeChatSessionEntity> CreateSessionAsync(Guid userId, Guid spaceId, string? title, CancellationToken ct);
    Task<bool> DeleteSessionAsync(Guid userId, Guid sessionId, CancellationToken ct);
    Task UpdateSessionAsync(KnowledgeChatSessionEntity session, CancellationToken ct);
    Task<List<KnowledgeChatMessageEntity>> ListMessagesAsync(Guid sessionId, int limit, CancellationToken ct);
    Task<KnowledgeChatMessageEntity> AddMessageAsync(
        Guid sessionId,
        string role,
        string content,
        string? mode,
        string? citationsJson,
        string? stepsJson,
        string? thinking,
        string? answerModel,
        string? graphEntitiesJson,
        CancellationToken ct);
}
