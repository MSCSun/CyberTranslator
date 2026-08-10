using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>漫剧单集/单条短视频。Status: 0=Draft 1=Generating 2=Ready 3=Failed</summary>
[SugarTable("DramaEpisode")]
public sealed class DramaEpisodeEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid ProjectId { get; set; }

    [SugarColumn(Length = 200, IsNullable = false)]
    public string Title { get; set; } = string.Empty;

    public int TargetDurationSeconds { get; set; } = 90;

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? ScriptJson { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? VideoPath { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? SubtitlePath { get; set; }

    public int Status { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? LastError { get; set; }

    public int SortOrder { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}

