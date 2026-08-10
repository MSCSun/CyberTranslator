using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("KnowledgeDocument")]
public sealed class KnowledgeDocumentEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid SourceId { get; set; }

    public Guid SpaceId { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(Length = 500)]
    public string Title { get; set; } = string.Empty;

    [SugarColumn(Length = 40, IsNullable = true)]
    public string? Language { get; set; }

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? Category { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? CategoryId { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? TagsJson { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Summary { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? EntitiesJson { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? FullTextPath { get; set; }

    public int ChunkCount { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}
