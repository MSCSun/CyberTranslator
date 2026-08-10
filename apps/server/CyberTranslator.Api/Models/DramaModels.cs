namespace CyberTranslator.Api.Models;

public static class DramaProjectStatus
{
    public const int Draft = 0;
    public const int Active = 1;
    public const int Archived = 2;
}

public static class DramaEpisodeStatus
{
    public const int Draft = 0;
    public const int Generating = 1;
    public const int Ready = 2;
    public const int Failed = 3;
}

public static class DramaJobStatus
{
    public const int Pending = 0;
    public const int Running = 1;
    public const int Completed = 2;
    public const int Failed = 3;
    public const int Cancelled = 4;
}

public static class DramaJobType
{
    public const int Script = 0;
    public const int Storyboard = 1;
    public const int CharacterSheet = 2;
    public const int CharacterPortrait = 3;
    public const int Keyframe = 4;
    public const int Render = 5;
    /// <summary>分镜图 → Ken Burns / Provider 动态镜头。</summary>
    public const int Motion = 6;

    /// <summary>
    /// 旧版 Render 也曾为 2。若 JobType=2 且 Provider 不是 Script/LLM，按 Render 处理。
    /// </summary>
    public static int Normalize(int jobType, string? providerName)
    {
        if (jobType != CharacterSheet) return jobType;
        if (string.IsNullOrWhiteSpace(providerName)) return CharacterSheet;
        if (providerName.Equals("Script", StringComparison.OrdinalIgnoreCase)
            || providerName.Equals("LLM", StringComparison.OrdinalIgnoreCase)
            || providerName.Equals("Character", StringComparison.OrdinalIgnoreCase))
        {
            return CharacterSheet;
        }

        return Render;
    }
}

public sealed record DramaEmotionPrompts(
    string? Neutral,
    string? Happy,
    string? Sad,
    string? Angry,
    string? Surprised);

public sealed record DramaScriptCharacter(
    string Name,
    string? Role,
    string? Appearance,
    string? Clothing,
    string? Features,
    string? VoiceHint,
    string? ImagePrompt,
    DramaEmotionPrompts? EmotionPrompts,
    IReadOnlyList<string>? ReferenceImagePaths,
    /// <summary>兼容旧 JSON appearanceHint。</summary>
    string? AppearanceHint = null);

public sealed record DramaScriptDialogueLine(string Speaker, string Text);

public sealed record DramaScriptShot(
    int Index,
    double DurationSec,
    string? Narration,
    IReadOnlyList<DramaScriptDialogueLine>? Dialogue,
    string? VisualPrompt,
    string? ShotSize,
    string? CameraMove,
    string? Sfx,
    IReadOnlyList<string>? CharacterNames,
    string? KeyframePath,
    /// <summary>兼容旧 JSON camera（景别+运镜合并）。</summary>
    string? Camera = null,
    /// <summary>动态镜头相对路径（如 shots/001/clip.mp4）。</summary>
    string? ClipPath = null);

public sealed record DramaScriptDocument(
    string Synopsis,
    IReadOnlyList<DramaScriptCharacter> Characters,
    IReadOnlyList<DramaScriptShot> Shots);

public sealed record DramaProjectSummary(
    Guid Id,
    string Title,
    Guid NovelId,
    string? NovelTitle,
    Guid? SkillId,
    string? SkillName,
    int Status,
    int EpisodeCount,
    int ReadyEpisodeCount,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record DramaProjectDetail(
    Guid Id,
    Guid UserId,
    string Title,
    Guid NovelId,
    string? NovelTitle,
    Guid? ChapterFromId,
    Guid? ChapterToId,
    Guid? SkillId,
    string? SkillName,
    string? Description,
    string? ContextSummary,
    int Status,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyList<DramaEpisodeSummary> Episodes);

public sealed record DramaEpisodeSummary(
    Guid Id,
    Guid ProjectId,
    string Title,
    int TargetDurationSeconds,
    int Status,
    bool HasVideo,
    int ShotCount,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record DramaEpisodeDetail(
    Guid Id,
    Guid ProjectId,
    string Title,
    int TargetDurationSeconds,
    DramaScriptDocument? Script,
    int Status,
    string? VideoUrl,
    string? LastError,
    DramaGenerationJobSummary? ActiveJob,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record DramaGenerationJobSummary(
    Guid Id,
    Guid EpisodeId,
    int JobType,
    string ProviderName,
    int Status,
    double Progress,
    string? CurrentStep,
    string? ErrorMessage,
    DateTime CreatedAt,
    DateTime? CompletedAt);

/// <summary>任务进度推送（含中间结果资产，便于前端动态展示）。</summary>
public sealed record DramaJobProgressEvent(
    Guid JobId,
    Guid EpisodeId,
    double Progress,
    string? Step,
    string? Message = null,
    string? AssetKind = null,
    string? RelativePath = null,
    int? ShotIndex = null,
    string? CharacterName = null,
    bool ScriptUpdated = false);

public sealed record CreateDramaProjectRequest(
    string Title,
    Guid NovelId,
    Guid? ChapterFromId,
    Guid? ChapterToId,
    Guid? SkillId,
    string? Description,
    string? ContextSummary);

public sealed record UpdateDramaProjectRequest(
    string? Title,
    Guid? ChapterFromId,
    Guid? ChapterToId,
    Guid? SkillId,
    string? Description,
    string? ContextSummary,
    int? Status);

public sealed record CreateDramaEpisodeRequest(
    string Title,
    int? TargetDurationSeconds,
    Guid? SourceChapterId);

public sealed record UpdateDramaEpisodeRequest(
    string? Title,
    int? TargetDurationSeconds,
    DramaScriptDocument? Script);

/// <summary>漫剧 LLM 阶段（剧本/分镜/人物）可选调用参数。</summary>
public sealed record DramaLlmOptions(
    double? Temperature = null,
    string? ExtraHint = null,
    int? MaxShots = null,
    Guid? SourceChapterId = null);

/// <summary>漫剧图/视频阶段可选调用参数。</summary>
public sealed record DramaMediaOptions(
    string? ProviderName = null,
    string? AspectRatio = null,
    string? ImageSize = null,
    double? ClipDurationSec = null,
    bool? GenerateAudio = null,
    string? CharacterName = null,
    IReadOnlyList<int>? ShotIndexes = null);

public sealed record GenerateDramaScriptRequest(
    Guid? SourceChapterId = null,
    string? ExtraHint = null,
    double? Temperature = null,
    int? MaxShots = null);

public sealed record GenerateDramaStoryboardRequest(
    string? ExtraHint = null,
    double? Temperature = null,
    int? MaxShots = null);

public sealed record GenerateDramaCharactersRequest(
    string? ExtraHint = null,
    double? Temperature = null);

public sealed record GenerateDramaCharacterPortraitsRequest(
    string? ProviderName = null,
    string? CharacterName = null,
    string? AspectRatio = null,
    string? ImageSize = null);

public sealed record GenerateDramaKeyframesRequest(
    string? ProviderName = null,
    IReadOnlyList<int>? ShotIndexes = null,
    string? AspectRatio = null,
    string? ImageSize = null,
    double? ClipDurationSec = null);

public sealed record GenerateDramaMotionRequest(
    string? ProviderName = null,
    IReadOnlyList<int>? ShotIndexes = null,
    string? AspectRatio = null,
    double? ClipDurationSec = null,
    bool? GenerateAudio = null);

public sealed record RenderDramaEpisodeRequest(
    string? ProviderName,
    bool EnableTts = true,
    bool EnableBgm = true,
    Guid? BgmMusicProjectId = null,
    bool EnableSfx = true,
    bool AutoMatchBgm = true,
    /// <summary>仅生成各镜 TTS/SFX 等素材，不拼接成片（素材源工作流）。</summary>
    bool MaterialsOnly = false);

public sealed record DramaProviderItem(
    Guid Id,
    string ProviderName,
    string Purpose,
    string ApiBaseUrl,
    string? ModelName,
    string? ApiKeyMasked,
    bool HasApiSecret,
    bool IsEnabled,
    int Priority,
    int TimeoutSeconds,
    DateTime CreatedAt);

public sealed record UpsertDramaProviderRequest(
    string ProviderName,
    string? Purpose,
    string ApiBaseUrl,
    string? ApiKey,
    string? ApiSecret,
    string? ModelName,
    bool IsEnabled,
    int Priority,
    int TimeoutSeconds);

public sealed record DramaShotRequest(
    int ShotIndex,
    string VisualPrompt,
    double DurationSec,
    string? StylePrefix,
    string? ApiBaseUrl,
    string? ModelName,
    string? ReferenceImagePath = null,
    string? ApiSecret = null,
    long? Seed = null,
    string? AspectRatio = null,
    string? ImageSize = null,
    bool? GenerateAudio = null);

public sealed record DramaAssetHandle(string ExternalJobId, string ProviderName, string? LocalPath);

public sealed record DramaClipHandle(string ExternalJobId, string ProviderName, string? LocalPath);

public sealed record DramaGenerationStatus(
    string ExternalJobId,
    bool IsCompleted,
    bool IsFailed,
    double Progress,
    string? CurrentStep,
    string? ErrorMessage,
    string? OutputUrl);

public sealed record DramaJobSubmitPayload(
    int JobType,
    Guid? SourceChapterId,
    string? ExtraHint,
    string? ProviderName,
    bool EnableTts,
    bool EnableBgm,
    Guid? BgmMusicProjectId,
    string? CharacterName = null,
    IReadOnlyList<int>? ShotIndexes = null,
    double? Temperature = null,
    int? MaxShots = null,
    string? AspectRatio = null,
    string? ImageSize = null,
    double? ClipDurationSec = null,
    bool? GenerateAudio = null,
    bool EnableSfx = true,
    bool AutoMatchBgm = true,
    bool MaterialsOnly = false);

public sealed record DramaComposeShotInput(
    int Index,
    string? MediaPath,
    bool IsVideo,
    double DurationSec,
    string? SubtitleText,
    string? AudioPath,
    string? SfxPath = null,
    bool IsClimax = false);

/// <summary>漫剧素材库清单（整集）。</summary>
public sealed record DramaMaterialManifest(
    string ProjectTitle,
    string EpisodeTitle,
    Guid EpisodeId,
    bool HasScript,
    IReadOnlyList<DramaMaterialShotItem> Shots,
    IReadOnlyList<DramaMaterialFileItem> Characters,
    bool HasFinalVideo,
    bool HasSubtitles);

public sealed record DramaMaterialShotItem(
    int Index,
    double DurationSec,
    string? Narration,
    bool HasKeyframe,
    bool HasClip,
    bool HasTts,
    bool HasSfx,
    IReadOnlyList<DramaMaterialFileItem> Files);

public sealed record DramaMaterialFileItem(
    string RelativePath,
    string Role,
    bool Exists);
