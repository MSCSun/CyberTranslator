namespace CyberTranslator.Api.Models;

public sealed record SaveWeChatMpCredentialRequest(
    string AppId,
    string AppSecret,
    string? AuthorName = null,
    string? DefaultThumbMediaId = null);

public sealed record PublishPlatformCredentialStatus(
    string Platform,
    bool Configured,
    bool IsExpired,
    DateTime? ExpiresAt,
    DateTime? UpdatedAt,
    string? Hint);

public sealed record BindPublishPlatformRequest(
    string RemoteId,
    string? RemoteName = null,
    string? RemoteMetaJson = null);

public sealed record SubmitPlatformPublishRequest(
    string Mode);

public sealed record PublishPlatformTaskItem(
    Guid Id,
    string Platform,
    string Mode,
    int Status,
    string? ChapterTitle,
    string? RemoteItemId,
    int WordCount,
    string? LastError,
    int RetryCount,
    DateTime ScheduledUploadAt,
    DateTime CreatedAt,
    DateTime? CompletedAt);

public sealed record PublishPlatformBatchResult(
    int TaskCount,
    IReadOnlyList<PublishPlatformTaskItem> Tasks);
