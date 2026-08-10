namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeSpaceItem(
    Guid Id,
    string Name,
    string? Description,
    string? OntologyCode,
    int SourceCount,
    int ReadyCount,
    DateTime CreatedAt,
    DateTime? UpdatedAt);
