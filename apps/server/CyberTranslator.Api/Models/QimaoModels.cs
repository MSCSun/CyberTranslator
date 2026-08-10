namespace CyberTranslator.Api.Models;

public sealed record SaveQimaoCredentialRequest(
    string Cookie,
    string CsrfToken,
    DateTime? ExpiresAt = null);

public sealed record QimaoCredentialStatus(
    bool Configured,
    bool IsExpired,
    DateTime? ExpiresAt,
    DateTime? UpdatedAt);

public sealed record QimaoBookSummary(
    string BookId,
    string BookName,
    long? WordCount,
    long? ReadCount,
    int? CreationStatus);

public sealed record CreateQimaoBookRequest(
    string Title,
    int? CategoryId = null,
    int? Gender = null);

public sealed record BindQimaoBookRequest(
    string QimaoBookId,
    string? QimaoBookName = null);

/// <summary>浏览器自动化专用：仅保存七猫作品名/ID，不校验远程 API。</summary>
public sealed record BindQimaoBookManualRequest(
    string QimaoBookName,
    string? QimaoBookId = null);

public sealed record QimaoBookBindingItem(
    Guid Id,
    Guid NovelId,
    string QimaoBookId,
    string? QimaoBookName,
    string? DefaultVolumeId,
    string? DefaultVolumeName,
    int ContentKind,
    DateTime CreatedAt,
    DateTime? LastSyncedAt);

public sealed record QimaoShortStorySummary(
    string StoryId,
    string Title,
    long? WordCount);

public sealed record BindQimaoShortStoryRequest(
    string? QimaoStoryId,
    string? QimaoStoryName,
    string? CreateTitle,
    int? CategoryId,
    int? Gender);

public sealed record QimaoPublishShortStoryRequest(
    string Mode = "draft");

public sealed record QimaoChapterRemoteItem(
    string ItemId,
    string? Title,
    int? Status,
    long? PublishTime);

public sealed record QimaoPublishChapterRequest(
    IReadOnlyList<Guid> ChapterIds,
    string Mode = "draft",
    bool AllowRepublish = false);

public sealed record QimaoPublishTaskItem(
    Guid Id,
    Guid ChapterId,
    int ChapterNumber,
    string? ChapterTitle,
    string Mode,
    int Status,
    DateTime ScheduledUploadAt,
    string? QimaoItemId,
    int WordCount,
    string? LastError,
    int RetryCount,
    DateTime CreatedAt,
    DateTime? CompletedAt);

public sealed record QimaoPublishBatchResult(
    int Created,
    IReadOnlyList<QimaoPublishTaskItem> Tasks);

public sealed record QimaoCategoryItem(
    int CategoryId,
    string Name);

public sealed record QimaoPathProbeItem(
    string Operation,
    string Path,
    string Status,
    int? ApiCode,
    string Message,
    bool IsConfigured);

public sealed record QimaoPathProbeResult(
    bool CredentialValid,
    IReadOnlyList<QimaoPathProbeItem> Results,
    string ConfigHint);

public sealed record QimaoBrowserPublishPayloadRequest(
    IReadOnlyList<Guid> ChapterIds);

public sealed record QimaoBrowserPublishChapterItem(
    Guid ChapterId,
    int ChapterNumber,
    string Title,
    string Content,
    int WordCount);

/// <summary>供 Playwright 浏览器自动化脚本消费的发布载荷。</summary>
public sealed record QimaoBrowserPublishPayload(
    Guid NovelId,
    string NovelTitle,
    int FictionFormat,
    string? QimaoBookId,
    string? QimaoBookName,
    int ContentKind,
    IReadOnlyList<QimaoBrowserPublishChapterItem> Chapters,
    string PlaywrightHint);

/// <summary>将载荷写入服务端目录并返回可直接复制的 Playwright 命令。</summary>
public sealed record QimaoBrowserPublishExportResult(
    QimaoBrowserPublishPayload Payload,
    string FileName,
    string SavedFilePath,
    string PublishCommand);
