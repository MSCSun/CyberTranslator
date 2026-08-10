using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>分镜镜头资产记录（渲染后填充路径）。</summary>
[SugarTable("DramaShot")]
public sealed class DramaShotEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid EpisodeId { get; set; }

    public int ShotIndex { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? KeyframePath { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? ClipPath { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? AudioPath { get; set; }

    public double DurationSec { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}

