namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeExportBriefRequest(
    Guid SpaceId,
    string? Question = null,
    string? BriefMarkdown = null,
    IReadOnlyList<Guid>? ChunkIds = null);
