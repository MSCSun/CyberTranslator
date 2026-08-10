using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>音乐生成任务。Status: 0=Pending 1=Running 2=Completed 3=Failed 4=Cancelled</summary>
[SugarTable("MusicGenerationJob")]
public sealed class MusicGenerationJobEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid ProjectId { get; set; }

    public Guid TrackId { get; set; }

    [SugarColumn(Length = 50, IsNullable = false)]
    public string ProviderName { get; set; } = string.Empty;

    [SugarColumn(Length = 200, IsNullable = true)]
    public string? ExternalJobId { get; set; }

    /// <summary>后台 worker 提交 Suno 等 Provider 时使用的参数 JSON。</summary>
    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? SubmitPayloadJson { get; set; }

    public int Status { get; set; }

    public double Progress { get; set; }

    [SugarColumn(Length = 200, IsNullable = true)]
    public string? CurrentStep { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? ErrorMessage { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? CompletedAt { get; set; }
}

