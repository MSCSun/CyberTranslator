namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeQdrantPointItem(
    Guid ChunkId,
    Guid DocumentId,
    Guid SourceId,
    string Title,
    string? Category,
    IReadOnlyList<string> Tags);
