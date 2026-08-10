using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("NovelContent")]
public sealed class NovelContentEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid NovelId { get; set; }

    public Guid ChapterId { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Content { get; set; }

    [SugarColumn(IsNullable = true)]
    public int? TokenCount { get; set; }

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? AiModel { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}

