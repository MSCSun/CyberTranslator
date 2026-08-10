using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("KnowledgeCrawlSite")]
public sealed class KnowledgeCrawlSiteEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid SpaceId { get; set; }

    [SugarColumn(Length = 500)]
    public string SeedUrl { get; set; } = string.Empty;

    [SugarColumn(Length = 200)]
    public string AllowedHost { get; set; } = string.Empty;

    public int MaxDepth { get; set; } = 1;

    public int MaxPages { get; set; } = 20;

    public bool IsEnabled { get; set; } = true;

    /// <summary>该站抓取的 source 继承此类别</summary>
    [SugarColumn(IsNullable = true)]
    public Guid? CategoryId { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? LastCrawledAt { get; set; }

    public DateTime CreatedAt { get; set; }
}
