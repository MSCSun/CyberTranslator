namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeSearchRequest(
    Guid SpaceId,
    string Query,
    string? Category = null,
    IReadOnlyList<string>? Tags = null,
    int? TopK = null);
