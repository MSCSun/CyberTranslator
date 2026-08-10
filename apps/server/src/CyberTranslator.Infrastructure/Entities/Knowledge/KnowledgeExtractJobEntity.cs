using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>Status: 0=Pending 1=Running 2=Completed 3=Failed</summary>
[SugarTable("KnowledgeExtractJob")]
public sealed class KnowledgeExtractJobEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid SpaceId { get; set; }

    public Guid SourceId { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? DocumentId { get; set; }

    public int Status { get; set; }

    public double Progress { get; set; }

    [SugarColumn(Length = 200, IsNullable = true)]
    public string? CurrentStep { get; set; }

    public int EntityCount { get; set; }

    public int RelationCount { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? ErrorMessage { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? CompletedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}
