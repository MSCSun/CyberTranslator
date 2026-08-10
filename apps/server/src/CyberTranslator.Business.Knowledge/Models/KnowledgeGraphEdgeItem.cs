namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeGraphEdgeItem(
    Guid Id,
    string Type,
    Guid FromId,
    Guid ToId,
    Guid SourceId);
