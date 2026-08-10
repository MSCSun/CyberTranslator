using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("NovelChapter")]
public sealed class NovelChapterEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid NovelId { get; set; }

    public int ChapterNumber { get; set; }

    [SugarColumn(Length = 200, IsNullable = true)]
    public string? Title { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Description { get; set; }

    /// <summary>
    /// 0=未生成 1=已生成正文 2=已修订
    /// </summary>
    public int Status { get; set; }

    /// <summary>
    /// 目标字数
    /// </summary>
    [SugarColumn(DefaultValue = "3000")]
    public int WordCountTarget { get; set; } = 3000;

    public int SortOrder { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? GeneratedAt { get; set; }
}

