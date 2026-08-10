namespace CyberTranslator.Api.Models;

// ─── Novel 项目 ──────────────────────────────────────────────

public sealed record CreateNovelRequest(
    string Title,
    string? UserDescription,
    string? Genre,
    int AudienceGender = 3);

public sealed record NovelSummary(
    Guid Id,
    string Title,
    string? Genre,
    int Status,
    int SerialStatus,
    int PublishMark,
    int ChapterCount,
    int GeneratedChapterCount,
    string? ProtagonistName,
    string? SynopsisPreview,
    int ProjectType,
    int ParseStatus,
    int FictionFormat,
    int AudienceGender,
    string? ContentTags,
    int MaxWordCount,
    int TotalWordCount,
    string? CoverImageUrl,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record NovelDetail(
    Guid Id,
    Guid UserId,
    string Title,
    string? Genre,
    string? UserDescription,
    string? ReferenceFileName,
    string? OutlineFilePath,
    string? SkillFilePath,
    int Status,
    int SerialStatus,
    int PublishMark,
    int ProjectType,
    Guid? SourceReferenceId,
    string? StylePreset,
    int ParseStatus,
    int FictionFormat,
    int AudienceGender,
    string? ContentTags,
    int MaxWordCount,
    string? CoverImageUrl,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    DateTime? PublishedAt);

public sealed record NovelBookProfile(
    Guid Id,
    string Title,
    string? Genre,
    int Status,
    int SerialStatus,
    int PublishMark,
    int ChapterCount,
    int GeneratedChapterCount,
    string? ProtagonistName,
    string? ProtagonistDescription,
    string? Synopsis,
    string? OutlinePreview,
    string? WorldbuildingPreview,
    int FictionFormat,
    int AudienceGender,
    string? ContentTags,
    int MaxWordCount,
    int TotalWordCount,
    string? CoverImageUrl,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    DateTime? PublishedAt,
    IReadOnlyList<NovelChapterItem> Chapters);

public sealed record UpdateNovelBookRequest(
    int? SerialStatus = null,
    int? PublishMark = null,
    int? AudienceGender = null);

public sealed record CreateFromBriefRequest(
    string Title,
    string Overview,
    string Style,
    string? Genre,
    int AudienceGender = 3);

public sealed record CreateShortStoryRequest(
    string Title,
    string Overview,
    string? Genre,
    int AudienceGender,
    string[]? ContentTags,
    Guid[]? SkillIds,
    int? MaxWordCount = null);

public sealed record ShortStoryCreateResult(
    Guid NovelId,
    Guid ChapterId,
    NovelDetail Novel,
    NovelChapterItem Chapter);

public sealed record ShortStoryQualityResult(
    bool Passed,
    int WordCount,
    IReadOnlyList<string> Issues);

public sealed record CreateFromReferenceRequest(
    Guid ReferenceId,
    string? CreativeBrief,
    string? NewTitle,
    int ChapterCount = 20,
    int WordCountPerChapter = 3000,
    int AudienceGender = 3);

public sealed record ReferenceSummary(
    Guid Id,
    string Title,
    int ParseStatus,
    int ChapterCount,
    int CharacterCount,
    int SampledChapterCount,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record ReferenceDetail(
    Guid Id,
    string Title,
    int ParseStatus,
    int ChapterCount,
    int CharacterCount,
    int SampledChapterCount,
    string? OutlinePreview,
    string? WorldbuildingPreview,
    string? AnalysisPreview,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record ReferenceChapterItem(
    Guid Id,
    int ChapterNumber,
    string? Title,
    string? Summary,
    bool IsSampled,
    DateTime? AnalyzedAt);

public sealed record ReferenceCharacterItem(
    Guid Id,
    string Name,
    string? Alias,
    string? Role,
    string? Description,
    string? Personality,
    string? SpeakingStyle,
    string? HabitualActions,
    string? Relationships,
    string? PlotState,
    string? MdContent,
    int SortOrder);

// ─── 解析结果 ────────────────────────────────────────────────

public sealed record ParseResult(
    string StyleAnalysis,
    string StructureAnalysis,
    string OutlineMarkdown,
    string SkillMarkdown,
    string AnalysisMarkdown);

public sealed record CreativeFrameworkRequest(
    string CreativeBrief,
    int ChapterCount = 20,
    int WordCountPerChapter = 3000);

public sealed record CreativeFrameworkResult(
    string OutlineMarkdown,
    string WorldbuildingMarkdown,
    string CharacterMarkdown,
    string FrameworkMarkdown,
    IReadOnlyList<NovelChapterItem> Chapters,
    string? NewTitle = null,
    Guid? NovelId = null);

public sealed record PolishChapterRequest(
    int? MinWordCount = null,
    string? PolishInstruction = null);

public sealed record ChapterConsistencyResult(
    bool Passed,
    string ReportMarkdown);

public sealed record ChapterConsistencyChapterResult(
    Guid ChapterId,
    int ChapterNumber,
    string? Title,
    ChapterConsistencyResult Result);

public sealed record ChapterPolishResult(
    Guid ChapterId,
    string Content,
    int WordCount,
    string ReportMarkdown);

public sealed record DetectTyposRequest(IReadOnlyList<Guid> ChapterIds);

public sealed record TypoSuggestionItem(
    Guid Id,
    string Original,
    string Suggestion,
    string? Reason,
    string? ContextSnippet);

public sealed record ChapterTypoResult(
    Guid ChapterId,
    int ChapterNumber,
    string? Title,
    IReadOnlyList<TypoSuggestionItem> Typos);

public sealed record DetectTyposBatchResult(
    IReadOnlyList<ChapterTypoResult> Chapters,
    int TotalTypoCount);

public sealed record TypoFixDecision(
    Guid ChapterId,
    Guid TypoId,
    string Original,
    string Suggestion,
    bool Accept,
    string? ContextSnippet = null);

public sealed record ApplyTypoFixesRequest(IReadOnlyList<TypoFixDecision> Fixes);

public sealed record ChapterTypoApplyResult(
    Guid ChapterId,
    int AppliedCount,
    int SkippedCount,
    string? Content);

public sealed record ApplyTypoFixesResult(
    IReadOnlyList<ChapterTypoApplyResult> Chapters,
    int TotalApplied);

public sealed record CheckSensitiveWordsRequest(
    IReadOnlyList<Guid> ChapterIds,
    bool UseAiReplacement = true,
    bool UseAiDetection = true);

public sealed record SensitiveWordHitItem(
    Guid Id,
    string Word,
    string? CanonicalWord,
    string CategoryId,
    string CategoryName,
    string Severity,
    string? Replacement,
    string? ReplacementReason,
    string ContextSnippet,
    int Position);

public sealed record ChapterSensitiveWordResult(
    Guid ChapterId,
    int ChapterNumber,
    string? Title,
    IReadOnlyList<SensitiveWordHitItem> Hits);

public sealed record SensitiveWordCategorySummary(
    string Id,
    string Name,
    string Severity,
    int WordCount);

public sealed record SensitiveWordCatalogInfo(
    string ConfigPath,
    IReadOnlyList<SensitiveWordCategorySummary> Categories,
    int TotalWordCount);

public sealed record CheckSensitiveWordsBatchResult(
    IReadOnlyList<ChapterSensitiveWordResult> Chapters,
    int TotalHitCount,
    SensitiveWordCatalogInfo Catalog);

public sealed record SensitiveWordFixDecision(
    Guid ChapterId,
    Guid HitId,
    string Word,
    string Replacement,
    bool Accept,
    int? Position = null,
    string? ContextSnippet = null);

public sealed record ApplySensitiveWordFixesRequest(IReadOnlyList<SensitiveWordFixDecision> Fixes);

public sealed record ChapterSensitiveWordApplyResult(
    Guid ChapterId,
    int AppliedCount,
    int SkippedCount,
    int RemainingHitCount,
    string? Content);

public sealed record ApplySensitiveWordFixesResult(
    IReadOnlyList<ChapterSensitiveWordApplyResult> Chapters,
    int TotalApplied,
    int TotalSkipped,
    int TotalRemainingHits);

// ─── 角色 ────────────────────────────────────────────────────

public sealed record NovelCharacterItem(
    Guid Id,
    string Name,
    string? Alias,
    string? Role,
    string? Description,
    string? Personality,
    string? Backstory,
    string? Appearance,
    string? Goal,
    string? SpeakingStyle,
    string? HabitualActions,
    string? Relationships,
    string? PlotState,
    string? MdFilePath,
    bool IsFromReference,
    int SortOrder);

public sealed record SaveCharacterRequest(
    Guid? Id,
    string Name,
    string? Alias,
    string? Role,
    string? Description,
    string? Personality,
    string? Backstory,
    string? Appearance,
    string? Goal,
    string? SpeakingStyle,
    string? HabitualActions,
    string? Relationships,
    string? PlotState,
    int SortOrder);

public sealed record SaveCharactersRequest(
    IReadOnlyList<SaveCharacterRequest> Characters);

public sealed record SyncCharactersFromChapterResult(
    Guid ChapterId,
    int AddedCount,
    int UpdatedCount,
    IReadOnlyList<NovelCharacterItem> Characters);

public sealed record ReconcileCharactersFromContentRequest(
    IReadOnlyList<Guid>? ChapterIds = null);

public sealed record ReconcileCharactersFromContentResult(
    int RemovedCount,
    int AddedCount,
    int UpdatedCount,
    IReadOnlyList<string> RemovedNames,
    IReadOnlyList<string> AddedNames,
    int AnalyzedChapterCount,
    IReadOnlyList<NovelCharacterItem> Characters);

public sealed record CharacterRelationItem(
    Guid CharacterAId,
    string CharacterAName,
    Guid CharacterBId,
    string CharacterBName,
    string? RelationType,
    string? Description,
    double Strength);

public sealed record CharacterGraphData(
    IReadOnlyList<CharacterNode> Nodes,
    IReadOnlyList<CharacterEdge> Edges);

public sealed record CharacterNode(
    Guid Id,
    string Name,
    string? Role,
    double Importance);

public sealed record CharacterEdge(
    Guid SourceId,
    Guid TargetId,
    string? RelationType,
    double Strength);

// ─── 卷 ──────────────────────────────────────────────────────

public sealed record NovelVolume(
    Guid Id,
    string Name,
    int VolumeNumber,
    int ChapterStart,
    int ChapterEnd);

// ─── 章节 ────────────────────────────────────────────────────

public sealed record NovelChapterItem(
    Guid Id,
    int ChapterNumber,
    string? Title,
    string? Description,
    int Status,
    int WordCountTarget = 3000);

public sealed record GenerateChaptersRequest(
    int ChapterCount = 20,
    int WordCountPerChapter = 3000);

public sealed record GenerateVolumePlanRequest(
    int TotalChapterCount = 1200,
    int ChaptersPerVolume = 100,
    int WordCountPerChapter = 10000);

public sealed record NovelVolumeItem(
    Guid Id,
    int VolumeNumber,
    string Name,
    string? Description,
    string? MainPlot,
    string? EmotionalArc,
    int ChapterStart,
    int ChapterEnd,
    string? VolumeSkill,
    int Status);

public sealed record GenerateVolumeChaptersRequest(
    Guid VolumeId,
    int WordCountPerChapter = 10000);

// ─── 内容 ────────────────────────────────────────────────────

public sealed record NovelContentItem(
    Guid ChapterId,
    int ChapterNumber,
    string? Title,
    string? Content,
    int? TokenCount,
    string? AiModel);

public sealed record PublishResult(
    Guid NovelId,
    string FinalFilePath,
    int TotalChapters,
    int TotalTokens);

public sealed record NovelExportRequest(string Format);

public sealed record NovelExportResult(
    Guid Id,
    Guid NovelId,
    string Format,
    string FilePath,
    string FileName,
    int TotalChapters,
    DateTime CreatedAt);

// ─── 分析进度 ──────────────────────────────────────────────

public sealed record AnalysisProgress(
    string Step,
    string Text,
    string? AiOperation = null);

// ─── SKILL 管理 ────────────────────────────────────────────

public sealed record SkillDetail(
    Guid NovelId,
    string Content);

public sealed record SkillUpdateRequest(
    string Content);

public sealed record SkillCombineRequest(
    string[] SkillContents);

// ─── 生成任务（中断/续跑） ────────────────────────────────────

/// <summary>Status: 0=Pending 1=Running 2=Paused 3=Completed 4=Failed 5=Cancelled</summary>
public sealed record NovelJobItem(
    Guid Id,
    Guid NovelId,
    Guid? ChapterId,
    Guid? VolumeId,
    string JobType,
    int Status,
    double Progress,
    string? CurrentStep,
    string? LogText,
    string? CheckpointJson,
    string? StreamText,
    string? LastError,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    DateTime? CompletedAt);

public sealed record AiStreamChunk(
    Guid JobId,
    string Operation,
    string Text,
    bool Done);

public sealed record JobControlResult(
    Guid JobId,
    int Status,
    string Message);

public sealed record NovelDailyGenerationStatItem(
    string Date,
    int Count);

public sealed record NovelDailyGenerationStatsResult(
    IReadOnlyList<NovelDailyGenerationStatItem> Days,
    int TotalCount,
    int MaxDailyCount,
    int ActiveDays);

public sealed record VolumeChapterStreamUpdate(
    string? TextChunk,
    IReadOnlyList<NovelChapterItem>? SavedChapters,
    string? ProgressMessage);

// ─── 写作配置 ──────────────────────────────────────────────

public sealed record NovelWritingSettings(
    int ChapterAnalysisConcurrency,
    int ChapterAnalysisConcurrencyMin,
    int ChapterAnalysisConcurrencyMax,
    int SampleFirstChapterCount,
    int SampleInterval,
    int MaxChaptersToAnalyze,
    string? ExportDirectory,
    string DefaultExportDirectoryHint,
    string? QimaoBrowserPublishPayloadDirectory,
    string DefaultQimaoBrowserPublishPayloadDirectoryHint,
    string? QimaoBrowserPublishToolDirectory,
    string DefaultQimaoBrowserPublishToolDirectoryHint);

public sealed record UpdateNovelWritingSettingsRequest(
    int ChapterAnalysisConcurrency,
    string? ExportDirectory = null,
    string? QimaoBrowserPublishPayloadDirectory = null,
    string? QimaoBrowserPublishToolDirectory = null);
