namespace CyberTranslator.Api.Models;

public sealed record SaveFanqieCredentialRequest(
    string Cookie,
    string CsrfToken,
    DateTime? ExpiresAt = null);

public sealed record FanqieCredentialStatus(
    bool Configured,
    bool IsExpired,
    DateTime? ExpiresAt,
    DateTime? UpdatedAt);

public sealed record FanqieBookSummary(
    string BookId,
    string BookName,
    long? WordCount,
    long? ReadCount,
    int? CreationStatus);

public sealed record CreateFanqieBookRequest(
    string Title,
    int? CategoryId = null,
    int? Gender = null);

public sealed record BindFanqieBookRequest(
    string FanqieBookId,
    string? FanqieBookName = null);

public sealed record FanqieBookBindingItem(
    Guid Id,
    Guid NovelId,
    string FanqieBookId,
    string? FanqieBookName,
    string? DefaultVolumeId,
    string? DefaultVolumeName,
    int ContentKind,
    DateTime CreatedAt,
    DateTime? LastSyncedAt);

public sealed record FanqieShortStorySummary(
    string StoryId,
    string Title,
    long? WordCount);

public sealed record BindFanqieShortStoryRequest(
    string? FanqieStoryId,
    string? FanqieStoryName,
    string? CreateTitle,
    int? CategoryId,
    int? Gender);

public sealed record FanqiePublishShortStoryRequest(
    string Mode);

public sealed record FanqieChapterRemoteItem(
    string ItemId,
    string? Title,
    int? Status,
    long? PublishTime);

public sealed record FanqiePublishChapterRequest(
    IReadOnlyList<Guid> ChapterIds,
    string Mode,
    DateTime? FirstPublishAt = null,
    int? IntervalHours = null,
    bool AllowRepublish = false);

public sealed record FanqiePublishTaskItem(
    Guid Id,
    Guid ChapterId,
    int ChapterNumber,
    string? ChapterTitle,
    string Mode,
    int Status,
    DateTime ScheduledUploadAt,
    DateTime? FanqiePublishAt,
    string? FanqieItemId,
    int WordCount,
    string? LastError,
    int RetryCount,
    DateTime CreatedAt,
    DateTime? CompletedAt);

public sealed record FanqiePublishBatchResult(
    int Created,
    IReadOnlyList<FanqiePublishTaskItem> Tasks);

public sealed record FanqieCategoryItem(
    int CategoryId,
    string Name);

public sealed record FanqieShortStoryPathProbeItem(
    string Operation,
    string Path,
    string Status,
    int? ApiCode,
    string Message,
    bool IsConfigured);

public sealed record FanqieShortStoryProbeResult(
    bool CredentialValid,
    IReadOnlyList<FanqieShortStoryPathProbeItem> Results,
    string ConfigHint);
