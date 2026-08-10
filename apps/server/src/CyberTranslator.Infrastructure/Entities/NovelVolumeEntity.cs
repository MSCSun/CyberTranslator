using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("NovelVolume")]
public sealed class NovelVolumeEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid NovelId { get; set; }

    public int VolumeNumber { get; set; }

    [SugarColumn(Length = 200, IsNullable = false)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Description { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? MainPlot { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? EmotionalArc { get; set; }

    public int ChapterStart { get; set; }

    public int ChapterEnd { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? VolumeSkill { get; set; }

    public int Status { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}

