using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("NovelCharacter")]
public sealed class NovelCharacterEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid NovelId { get; set; }

    [SugarColumn(Length = 200, IsNullable = false)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(Length = 200, IsNullable = true)]
    public string? Alias { get; set; }

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? Role { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Description { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Personality { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Backstory { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Appearance { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Goal { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? SpeakingStyle { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? HabitualActions { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Relationships { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? PlotState { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? MdFilePath { get; set; }

    [SugarColumn(DefaultValue = "0")]
    public bool IsFromReference { get; set; }

    public int SortOrder { get; set; }

    public DateTime CreatedAt { get; set; }
}

