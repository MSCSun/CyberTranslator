using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("NovelReferenceChapter")]
public sealed class NovelReferenceChapterEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid NovelId { get; set; }

    public int ChapterNumber { get; set; }

    [SugarColumn(Length = 300, IsNullable = true)]
    public string? Title { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? RawContent { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? CleanedContent { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Summary { get; set; }

    public bool IsSampled { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? AnalyzedAt { get; set; }

    public DateTime CreatedAt { get; set; }
}

