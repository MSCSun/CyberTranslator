namespace CyberTranslator.Api.Models;

public sealed record ShortStoryBatchTopicInput(
    string Title,
    string Overview,
    string? Genre = null,
    string? Tags = null);

public sealed record CreateShortStoryBatchRequest(
    string? Name,
    int? TargetCount,
    IReadOnlyList<ShortStoryBatchTopicInput>? Items,
    Guid[]? SkillIds,
    int AudienceGender = 3,
    int MaxWordCount = 10000,
    int Concurrency = 2,
    bool AutoPolish = false,
    string[]? AutoPublishPlatforms = null,
    int PublishIntervalMinutes = 30);

public sealed record ShortStoryBatchSummary(
    Guid Id,
    string Name,
    int TargetCount,
    int Status,
    int PendingCount,
    int RunningCount,
    int DoneCount,
    int FailedCount,
    DateTime CreatedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt);

public sealed record ShortStoryBatchDetail(
    Guid Id,
    string Name,
    int TargetCount,
    int Status,
    int AudienceGender,
    int MaxWordCount,
    int Concurrency,
    bool AutoPolish,
    string[] AutoPublishPlatforms,
    int PublishIntervalMinutes,
    Guid[] SkillIds,
    int PendingCount,
    int RunningCount,
    int DoneCount,
    int FailedCount,
    int NeedsReviewCount,
    DateTime CreatedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt);

public sealed record ShortStoryBatchItemDto(
    Guid Id,
    int SortOrder,
    string Title,
    string Overview,
    string? Genre,
    string? Tags,
    Guid? NovelId,
    int Status,
    string? Error,
    DateTime CreatedAt,
    DateTime? CompletedAt);

public sealed record ImportShortStoryTopicsResult(
    IReadOnlyList<ShortStoryBatchTopicInput> Items,
    int Count);

public sealed record SuggestShortStoryTopicsRequest(
    string Material,
    int Count = 10,
    int AudienceGender = 3,
    string? GenreHint = null);

public sealed record SuggestShortStoryTopicsResult(
    IReadOnlyList<ShortStoryBatchTopicInput> Topics,
    string InteractionText);

public sealed record ExportShortStoryTopicsCsvRequest(
    IReadOnlyList<ShortStoryBatchTopicInput> Items);

public sealed record ExportShortStoryTopicsCsvResult(string CsvText);

public sealed record BatchCampaignPublishRequest(
    string[] Platforms,
    int PublishIntervalMinutes = 30);

public sealed record BatchCampaignPublishResult(
    int TasksCreated,
    int NovelCount);
