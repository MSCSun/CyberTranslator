using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("PrototypeProject")]
public sealed class PrototypeProjectEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(Length = 200, IsNullable = false)]
    public string Title { get; set; } = string.Empty;

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = false)]
    public string Idea { get; set; } = string.Empty;

    [SugarColumn(IsNullable = true)]
    public Guid? SkillId { get; set; }

    /// <summary>0 Draft 1 Generating 2 Ready 3 Failed</summary>
    public int Status { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}

[SugarTable("PrototypeGeneration")]
public sealed class PrototypeGenerationEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid ProjectId { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = false)]
    public string IdeaSnapshot { get; set; } = string.Empty;

    [SugarColumn(IsNullable = true)]
    public Guid? SkillId { get; set; }

    /// <summary>0 Pending 1 Running 2 Completed 3 Failed 4 AwaitingConfirm</summary>
    public int Status { get; set; }

    public double Progress { get; set; }

    [SugarColumn(Length = 200, IsNullable = true)]
    public string? CurrentStep { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? AnalysisText { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Html { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Css { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? FullDocument { get; set; }

    /// <summary>页面规划 JSON（多页套装）</summary>
    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? PlanJson { get; set; }

    /// <summary>各页面生成结果 JSON</summary>
    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? ScreensJson { get; set; }

    /// <summary>suite | single</summary>
    [SugarColumn(Length = 40, IsNullable = true)]
    public string? Mode { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? ErrorMessage { get; set; }

    [SugarColumn(Length = 200, IsNullable = true)]
    public string? ModelName { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? CompletedAt { get; set; }
}

[SugarTable("PrototypeEvent")]
public sealed class PrototypeEventEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid GenerationId { get; set; }

    /// <summary>info | chunk | step | error | done | plan | question | screen</summary>
    [SugarColumn(Length = 40, IsNullable = false)]
    public string Kind { get; set; } = "info";

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = false)]
    public string Message { get; set; } = string.Empty;

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? PayloadJson { get; set; }

    public DateTime CreatedAt { get; set; }
}

