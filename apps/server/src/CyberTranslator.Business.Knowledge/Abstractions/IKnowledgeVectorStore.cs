namespace CyberTranslator.Business.Knowledge.Abstractions;

public interface IKnowledgeVectorStore
{
    Task EnsureCollectionAsync(CancellationToken ct);
    Task EnsureMultimodalCollectionAsync(int vectorSize, CancellationToken ct);

    /// <summary>鍐欏叆鏂囨湰鍚戦噺锛決drant 涓嶅彲杈炬椂杩斿洖 false锛屼笉鎶涘紓甯搞€?/summary>
    Task<bool> TryUpsertChunkAsync(
        Guid userId,
        Guid spaceId,
        Guid sourceId,
        Guid documentId,
        Guid chunkId,
        string title,
        string? category,
        IReadOnlyList<string> tags,
        float[] vector,
        CancellationToken ct,
        KnowledgeVectorPayload? payload = null);

    Task<bool> TryUpsertMultimodalChunkAsync(
        Guid userId,
        Guid spaceId,
        Guid sourceId,
        Guid documentId,
        Guid chunkId,
        string title,
        string? category,
        IReadOnlyList<string> tags,
        float[] vector,
        int vectorSize,
        CancellationToken ct,
        KnowledgeVectorPayload? payload = null);

    Task DeleteBySourceAsync(Guid userId, Guid sourceId, CancellationToken ct);
    Task DeleteBySpaceAsync(Guid userId, Guid spaceId, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeVectorHit>> SearchAsync(
        Guid userId,
        Guid spaceId,
        float[] vector,
        int topK,
        double? scoreThreshold,
        string? category,
        IReadOnlyList<string>? tags,
        CancellationToken ct);

    Task<IReadOnlyList<KnowledgeVectorHit>> SearchMultimodalAsync(
        Guid userId,
        Guid spaceId,
        float[] vector,
        int vectorSize,
        int topK,
        double? scoreThreshold,
        CancellationToken ct,
        string? category = null,
        IReadOnlyList<string>? tags = null);

    Task<KnowledgeQdrantCollectionStatus> GetStatusAsync(CancellationToken ct);
    Task<IReadOnlyList<KnowledgeQdrantPointPreview>> ScrollPointsAsync(
        Guid userId,
        Guid spaceId,
        Guid? sourceId,
        int limit,
        CancellationToken ct);
}
