namespace CyberTranslator.Business.Knowledge.Models;

public sealed record CreateKnowledgeCrawlSiteRequest(
    Guid SpaceId,
    string SeedUrl,
    Guid CategoryId,
    int? MaxDepth = null,
    int? MaxPages = null);
