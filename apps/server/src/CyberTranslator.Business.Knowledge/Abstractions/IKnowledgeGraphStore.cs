using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Business.Knowledge.Abstractions;

public interface IKnowledgeGraphStore
{
    Task UpsertSubgraphAsync(
        Guid userId,
        Guid spaceId,
        Guid sourceId,
        IReadOnlyList<KnowledgeEntityNode> entities,
        IReadOnlyList<KnowledgeRelationEdge> relations,
        CancellationToken ct);

    Task DeleteBySourceAsync(Guid userId, Guid sourceId, CancellationToken ct);

    Task<(bool Reachable, string? Error)> PingAsync(CancellationToken ct = default);

    /// <summary>将空间全量实体/关系同步到 Neo4j（先按 space 清理再写入）。</summary>
    Task SyncSpaceAsync(
        Guid userId,
        Guid spaceId,
        IReadOnlyList<KnowledgeEntityNode> entities,
        IReadOnlyList<KnowledgeRelationEdge> relations,
        CancellationToken ct);
}
