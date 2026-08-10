namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeCrawlSiteItem(
    Guid Id,
    Guid SpaceId,
    string SeedUrl,
    string AllowedHost,
    int MaxDepth,
    int MaxPages,
    bool IsEnabled,
    DateTime? LastCrawledAt,
    DateTime CreatedAt,
    Guid? CategoryId = null,
    string? CategoryName = null);
