using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("KnowledgeChunk")]
public sealed class KnowledgeChunkEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid DocumentId { get; set; }

    public Guid SourceId { get; set; }

    public Guid SpaceId { get; set; }

    public Guid UserId { get; set; }

    public int ChunkIndex { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)")]
    public string Content { get; set; } = string.Empty;

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Summary { get; set; }

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? Anchor { get; set; }

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? VectorId { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? ParentChunkId { get; set; }

    /// <summary>parent | child</summary>
    [SugarColumn(Length = 20, IsNullable = true)]
    public string? ChunkRole { get; set; }

    /// <summary>text | image | audio | video | ocr | transcript</summary>
    [SugarColumn(Length = 40, IsNullable = true)]
    public string? Modality { get; set; }

    /// <summary>textified | multimodal | both</summary>
    [SugarColumn(Length = 40, IsNullable = true)]
    public string? Lane { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? HeadingPath { get; set; }

    [SugarColumn(IsNullable = true)]
    public int? Page { get; set; }

    [SugarColumn(IsNullable = true)]
    public int? Slide { get; set; }

    [SugarColumn(IsNullable = true)]
    public int? StartMs { get; set; }

    [SugarColumn(IsNullable = true)]
    public int? EndMs { get; set; }

    [SugarColumn(Length = 1000, IsNullable = true)]
    public string? AssetPath { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? BBoxJson { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? ProvenanceLabel { get; set; }

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? MmVectorId { get; set; }

    public int TokenEstimate { get; set; }

    public DateTime CreatedAt { get; set; }
}
