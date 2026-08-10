namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeVectorHit(
    Guid ChunkId,
    Guid DocumentId,
    Guid SourceId,
    Guid SpaceId,
    string Title,
    string? Category,
    IReadOnlyList<string> Tags,
    double Score,
    string? Lane = null,
    string? ProvenanceLabel = null);
