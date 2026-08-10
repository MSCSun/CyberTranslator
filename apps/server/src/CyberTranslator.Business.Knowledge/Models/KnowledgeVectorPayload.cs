namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeVectorPayload(
    Guid? ParentChunkId = null,
    string? Modality = null,
    string? Lane = null,
    string? HeadingPath = null,
    int? Page = null,
    int? StartMs = null,
    int? EndMs = null,
    string? ProvenanceLabel = null,
    string? ChunkRole = null);
