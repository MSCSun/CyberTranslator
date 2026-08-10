namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeChunkItem(
    Guid Id,
    Guid DocumentId,
    int ChunkIndex,
    string Content,
    string? Summary,
    string? Anchor,
    double? Score,
    Guid? ParentChunkId = null,
    string? ChunkRole = null,
    string? Modality = null,
    string? Lane = null,
    string? HeadingPath = null,
    int? Page = null,
    int? Slide = null,
    int? StartMs = null,
    int? EndMs = null,
    string? AssetPath = null,
    string? ProvenanceLabel = null,
    string? ParentContent = null);
