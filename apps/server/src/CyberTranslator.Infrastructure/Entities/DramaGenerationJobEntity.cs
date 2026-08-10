using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>漫剧生成任务。JobType: 0=Script 1=Storyboard 2=Render. Status: 0=Pending 1=Running 2=Completed 3=Failed 4=Cancelled</summary>
[SugarTable("DramaGenerationJob")]
public sealed class DramaGenerationJobEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid ProjectId { get; set; }

    public Guid EpisodeId { get; set; }

    public int JobType { get; set; }

    [SugarColumn(Length = 50, IsNullable = false)]
    public string ProviderName { get; set; } = string.Empty;

    [SugarColumn(Length = 200, IsNullable = true)]
    public string? ExternalJobId { get; set; }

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

