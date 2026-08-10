namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeAskCitation(
    int Index,
    Guid ChunkId,
    Guid DocumentId,
    Guid SourceId,
    string Title,
    string Excerpt,
    double Score,
    string? Anchor,
    string? ProvenanceLabel = null,
    string? Modality = null,
    string? HeadingPath = null,
    int? Page = null,
    int? StartMs = null,
    int? EndMs = null,
    string? AssetPath = null,
    Guid? ParentChunkId = null,
    string? ParentContent = null);
