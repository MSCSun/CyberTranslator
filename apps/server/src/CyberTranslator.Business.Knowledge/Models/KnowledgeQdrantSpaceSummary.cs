namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeQdrantSpaceSummary(
    Guid SpaceId,
    int SourceCount,
    int ChunkCount,
    int VectorizedCount,
    IReadOnlyList<KnowledgeQdrantSourceSummary> Sources,
    KnowledgeQdrantStatusItem Qdrant);
