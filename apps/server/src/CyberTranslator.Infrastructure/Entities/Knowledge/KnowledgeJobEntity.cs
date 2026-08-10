using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>JobType: 0=Ingest 1=Reindex 2=Export 3=Crawl. Status: 0=Pending 1=Running 2=Completed 3=Failed 4=Cancelled</summary>
[SugarTable("KnowledgeJob")]
public sealed class KnowledgeJobEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid SpaceId { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? SourceId { get; set; }

    public int JobType { get; set; }

    public int Status { get; set; }

    public double Progress { get; set; }

    [SugarColumn(Length = 200, IsNullable = true)]
    public string? CurrentStep { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? ErrorMessage { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? PayloadJson { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? CompletedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}
