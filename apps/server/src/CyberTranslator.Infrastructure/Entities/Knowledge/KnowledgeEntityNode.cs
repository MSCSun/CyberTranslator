using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("KnowledgeEntity")]
public sealed class KnowledgeEntityNode
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid SpaceId { get; set; }

    public Guid SourceId { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? DocumentId { get; set; }

    [SugarColumn(Length = 100)]
    public string Type { get; set; } = string.Empty;

    [SugarColumn(Length = 500)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? PropsJson { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? EvidenceChunkId { get; set; }

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? GraphNodeId { get; set; }

    public DateTime CreatedAt { get; set; }
}
