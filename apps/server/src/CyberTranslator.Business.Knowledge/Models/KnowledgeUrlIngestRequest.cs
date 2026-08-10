namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeUrlIngestRequest(
    Guid SpaceId,
    string Url,
    Guid CategoryId,
    string? Title = null);
