namespace CyberTranslator.Api.Models;

public static class PrototypeProjectStatus
{
    public const int Draft = 0;
    public const int Generating = 1;
    public const int Ready = 2;
    public const int Failed = 3;
}

public static class PrototypeGenerationStatus
{
    public const int Pending = 0;
    public const int Running = 1;
    public const int Completed = 2;
    public const int Failed = 3;
    public const int AwaitingConfirm = 4;
}

public static class PrototypeGenerationMode
{
    public const string Suite = "suite";
    public const string Single = "single";
}

public sealed record PrototypeProjectSummary(
    Guid Id,
    string Title,
    string IdeaPreview,
    int Status,
    int GenerationCount,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record PrototypeProjectDetail(
    Guid Id,
    string Title,
    string Idea,
    int Status,
    IReadOnlyList<PrototypeGenerationSummary> Generations,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record PrototypeGenerationSummary(
    Guid Id,
    Guid ProjectId,
    int Status,
    double Progress,
    string? CurrentStep,
    string? ModelName,
    string? ErrorMessage,
    string? Mode,
    DateTime CreatedAt,
    DateTime? CompletedAt);

public sealed record PrototypeGenerationDetail(
    Guid Id,
    Guid ProjectId,
    string IdeaSnapshot,
    int Status,
    double Progress,
    string? CurrentStep,
    string? AnalysisText,
    string? Html,
    string? Css,
    string? FullDocument,
    string? PlanJson,
    string? ScreensJson,
    string? Mode,
    string? ErrorMessage,
    string? ModelName,
    IReadOnlyList<PrototypeEventItem> Events,
    DateTime CreatedAt,
    DateTime? CompletedAt);

public sealed record PrototypeEventItem(
    Guid Id,
    string Kind,
    string Message,
    string? PayloadJson,
    DateTime CreatedAt);

public sealed record CreatePrototypeProjectRequest(string? Title, string Idea);

public sealed record UpdatePrototypeProjectRequest(string? Title, string? Idea);

public sealed record GeneratePrototypeRequest(string? Idea, string? Mode, Guid? SkillId);

public sealed record PrototypePlanAnswer(string QuestionId, string Answer);

public sealed record ConfirmPrototypePlanRequest(
    bool Approved,
    IReadOnlyList<PrototypePlanAnswer>? Answers,
    string? ExtraNote);

public sealed record ResumePrototypeScreensRequest(string? FromKey);

public sealed record PrototypePlanPageInput(
    string? Key,
    string Title,
    string? Description,
    IReadOnlyList<string>? FlowsTo);

public sealed record UpdatePrototypePlanRequest(
    string? AppName,
    string? Summary,
    IReadOnlyList<PrototypePlanPageInput>? Pages,
    string? ExtraNote);
