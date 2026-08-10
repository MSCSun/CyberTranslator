using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>
/// 小说 AI 生成任务。支持长时间处理的中断、续跑与节点持久化。
/// Status: 0=Pending 1=Running 2=Paused 3=Completed 4=Failed 5=Cancelled
/// </summary>
[SugarTable("NovelGenerationJob")]
public sealed class NovelGenerationJobEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid NovelId { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? VolumeId { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? ChapterId { get; set; }

    [SugarColumn(Length = 50, IsNullable = false)]
    public string JobType { get; set; } = string.Empty;

    public int Status { get; set; }

    public double Progress { get; set; }

    [SugarColumn(Length = 200, IsNullable = true)]
    public string? CurrentStep { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? LogText { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? CheckpointJson { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? StreamText { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? LastError { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? CompletedAt { get; set; }
}

