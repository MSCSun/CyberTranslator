using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("NovelExport")]
public sealed class NovelExportEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid NovelId { get; set; }

    [SugarColumn(Length = 20, IsNullable = false)]
    public string Format { get; set; } = string.Empty;

    [SugarColumn(Length = 500, IsNullable = false)]
    public string FilePath { get; set; } = string.Empty;

    [SugarColumn(Length = 255, IsNullable = false)]
    public string FileName { get; set; } = string.Empty;

    public int TotalChapters { get; set; }

    public DateTime CreatedAt { get; set; }
}

