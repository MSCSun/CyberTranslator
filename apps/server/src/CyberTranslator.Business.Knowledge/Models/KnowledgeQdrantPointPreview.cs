namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeQdrantPointPreview(
    Guid ChunkId,
    Guid DocumentId,
    Guid SourceId,
    string Title,
    string? Category,
    IReadOnlyList<string> Tags);
