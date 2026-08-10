using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>音乐曲目。Status: 0=Draft 1=Generating 2=Ready 3=Failed</summary>
[SugarTable("MusicTrack")]
public sealed class MusicTrackEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid ProjectId { get; set; }

    [SugarColumn(Length = 200, IsNullable = false)]
    public string Title { get; set; } = string.Empty;

    [SugarColumn(Length = 50, IsNullable = true)]
    public string? SectionType { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Lyrics { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? StylePrompt { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? AudioPath { get; set; }

    public int DurationMs { get; set; }

    public int Version { get; set; } = 1;

    public int SortOrder { get; set; }

    public int Status { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? LastError { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}

