using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>战役状态：0=Draft 1=Running 2=Paused 3=Completed 4=Cancelled</summary>
[SugarTable("ShortStoryBatchRun")]
public sealed class ShortStoryBatchRunEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(Length = 200, IsNullable = false)]
    public string Name { get; set; } = string.Empty;

    public int TargetCount { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? SkillIdsJson { get; set; }

    public int AudienceGender { get; set; } = 3;

    public int MaxWordCount { get; set; } = 10000;

    public int Concurrency { get; set; } = 2;

    public bool AutoPolish { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(500)", IsNullable = true)]
    public string? AutoPublishPlatformsJson { get; set; }

    public int PublishIntervalMinutes { get; set; }

    public int Status { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? StartedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? CompletedAt { get; set; }
}

/// <summary>项状态：0=Pending 1=Creating 2=Generating 3=Polishing 4=Done 5=Failed 6=NeedsReview</summary>
[SugarTable("ShortStoryBatchItem")]
public sealed class ShortStoryBatchItemEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid BatchRunId { get; set; }

    public Guid UserId { get; set; }

    public int SortOrder { get; set; }

    [SugarColumn(Length = 300, IsNullable = false)]
    public string Title { get; set; } = string.Empty;

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = false)]
    public string Overview { get; set; } = string.Empty;

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? Genre { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Tags { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? NovelId { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? ChapterId { get; set; }

    public int Status { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Error { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? CompletedAt { get; set; }
}

