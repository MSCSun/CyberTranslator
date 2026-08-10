namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeQdrantSearchHit(
    Guid ChunkId,
    Guid DocumentId,
    Guid SourceId,
    string Title,
    string? Category,
    IReadOnlyList<string> Tags,
    double Score);
