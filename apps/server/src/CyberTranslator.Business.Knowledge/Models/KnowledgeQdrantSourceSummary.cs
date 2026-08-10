namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeQdrantSourceSummary(
    Guid SourceId,
    string Title,
    int ChunkCount,
    int VectorizedCount,
    int Status,
    string StatusLabel);
