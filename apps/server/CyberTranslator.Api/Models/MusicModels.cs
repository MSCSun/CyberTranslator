namespace CyberTranslator.Api.Models;

public static class MusicProjectStatus
{
    public const int Draft = 0;
    public const int Active = 1;
    public const int Archived = 2;
}

public static class MusicTrackStatus
{
    public const int Draft = 0;
    public const int Generating = 1;
    public const int Ready = 2;
    public const int Failed = 3;
}

public static class MusicJobStatus
{
    public const int Pending = 0;
    public const int Running = 1;
    public const int Completed = 2;
    public const int Failed = 3;
    public const int Cancelled = 4;
}

public sealed record MusicProjectSummary(
    Guid Id,
    string Title,
    string? Genre,
    string? MoodTags,
    Guid? SkillId,
    string? SkillName,
    int Status,
    int TrackCount,
    int ReadyTrackCount,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record MusicProjectDetail(
    Guid Id,
    Guid UserId,
    string Title,
    string? Genre,
    string? MoodTags,
    string? Description,
    Guid? LinkedNovelId,
    Guid? SkillId,
    string? SkillName,
    int Status,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyList<MusicTrackSummary> Tracks);

public sealed record MusicTrackSummary(
    Guid Id,
    Guid ProjectId,
    string Title,
    string? SectionType,
    int Version,
    int Status,
    int DurationMs,
    bool HasAudio,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record MusicTrackDetail(
    Guid Id,
    Guid ProjectId,
    string Title,
    string? SectionType,
    string? Lyrics,
    string? StylePrompt,
    int Version,
    int Status,
    int DurationMs,
    string? AudioUrl,
    string? LastError,
    MusicGenerationJobSummary? ActiveJob,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record MusicGenerationJobSummary(
    Guid Id,
    Guid TrackId,
    string ProviderName,
    int Status,
    double Progress,
    string? CurrentStep,
    string? ErrorMessage,
    DateTime CreatedAt,
    DateTime? CompletedAt);

public sealed record CreateMusicProjectRequest(
    string Title,
    string? Genre,
    string? MoodTags,
    string? Description,
    Guid? LinkedNovelId,
    Guid? SkillId = null);

public sealed record UpdateMusicProjectRequest(
    string? Title,
    string? Genre,
    string? MoodTags,
    string? Description,
    int? Status,
    Guid? LinkedNovelId,
    Guid? SkillId = null);

public sealed record CreateMusicTrackRequest(
    string Title,
    string? SectionType,
    string? Lyrics,
    string? StylePrompt);

public sealed record UpdateMusicTrackRequest(
    string? Title,
    string? SectionType,
    string? Lyrics,
    string? StylePrompt);

public sealed record GenerateMusicTrackRequest(
    string? ProviderName,
    int? DurationSeconds,
    SunoGenerationOptions? Suno = null);

public sealed record MusicSunoDefaultsResponse(
    SunoGenerationOptions Defaults,
    string? SkillName,
    bool UsesCustomMode);

public sealed record GenerateLyricsRequest(
    string? Theme,
    string? Mood,
    string? Genre,
    string? Language,
    int? TargetDurationSeconds = null);

public sealed record GenerateMusicProjectIdeaRequest(
    string? Hint,
    string? GenrePreference,
    string? MoodPreference,
    Guid? SkillId = null);

public sealed record GeneratedMusicProjectIdea(
    string Title,
    string? Genre,
    string? MoodTags,
    string? Description);

public sealed record GenerateMusicLrcResponse(
    string Lrc,
    string Source,
    int LineCount,
    bool WhisperConfigured);

public sealed record TrimMusicTrackRequest(
    double StartSeconds,
    double EndSeconds,
    bool FadeIn,
    bool FadeOut);

public sealed record MusicProviderItem(
    Guid Id,
    string ProviderName,
    string ApiBaseUrl,
    string? ModelName,
    string? ApiKeyMasked,
    bool IsEnabled,
    int Priority,
    int TimeoutSeconds,
    DateTime CreatedAt);

public sealed record UpsertMusicProviderRequest(
    string ProviderName,
    string ApiBaseUrl,
    string? ApiKey,
    string? ModelName,
    bool IsEnabled,
    int Priority,
    int TimeoutSeconds);

public sealed record MusicGenerationHandle(string ExternalJobId, string ProviderName);

public sealed record MusicGenerationStatus(
    string ExternalJobId,
    bool IsCompleted,
    bool IsFailed,
    double Progress,
    string? CurrentStep,
    string? ErrorMessage,
    string? OutputUrl);

public sealed record MusicGenerationRequest(
    string StylePrompt,
    string? Lyrics,
    int DurationSeconds,
    string? SongTitle = null,
    bool Instrumental = false,
    string? ApiBaseUrl = null,
    string? ModelName = null,
    string? NegativeTags = null,
    string? DescriptionOverride = null);

/// <summary>生成任务入队后由后台 worker 提交 Provider 的参数快照。</summary>
public sealed record MusicJobSubmitPayload(
    string StylePrompt,
    string? Lyrics,
    int DurationSeconds,
    string? SongTitle,
    bool Instrumental,
    string? ApiBaseUrl,
    string? ModelName,
    string? NegativeTags,
    string? DescriptionOverride);
