using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>Status: 0=Pending 1=Parsing 2=Extracting 3=Indexing 4=Ready 5=Failed</summary>
[SugarTable("KnowledgeSource")]
public sealed class KnowledgeSourceEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid SpaceId { get; set; }

    public Guid UserId { get; set; }

    /// <summary>upload | url | crawl</summary>
    [SugarColumn(Length = 40)]
    public string SourceType { get; set; } = "upload";

    [SugarColumn(Length = 500)]
    public string Title { get; set; } = string.Empty;

    [SugarColumn(Length = 1000, IsNullable = true)]
    public string? OriginalFileName { get; set; }

    [SugarColumn(Length = 2000, IsNullable = true)]
    public string? SourceUrl { get; set; }

    [SugarColumn(Length = 1000, IsNullable = true)]
    public string? StoragePath { get; set; }

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? ContentHash { get; set; }

    [SugarColumn(Length = 120, IsNullable = true)]
    public string? MimeType { get; set; }

    public int Status { get; set; }

    public int WordCount { get; set; }

    /// <summary>图谱抽取：0=None 1=Pending 2=Running 3=Ready 4=Failed</summary>
    public int GraphExtractStatus { get; set; }

    public int GraphEntityCount { get; set; }

    public int GraphRelationCount { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? LastError { get; set; }

    /// <summary>native | layout_ocr | whisper | media_metadata | image_native</summary>
    [SugarColumn(Length = 40, IsNullable = true)]
    public string? ParseEngine { get; set; }

    /// <summary>text | image | audio | video | ocr</summary>
    [SugarColumn(Length = 40, IsNullable = true)]
    public string? PrimaryModality { get; set; }

    /// <summary>行业/分区类别（入库必选）</summary>
    [SugarColumn(IsNullable = true)]
    public Guid? CategoryId { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}
