using CyberTranslator.Infrastructure.Abstractions;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services.Fanqie;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;

namespace CyberTranslator.Api.Services;

public interface INovelService
{
    // 项目管理
    Task<NovelDetail> CreateProjectAsync(Guid userId, CreateNovelRequest request, Stream? fileStream, string? fileName, CancellationToken ct);
    Task<NovelDetail> CreateFromBriefAsync(Guid userId, CreateFromBriefRequest request, CancellationToken ct);
    Task<ShortStoryCreateResult> CreateShortStoryAsync(Guid userId, CreateShortStoryRequest request, CancellationToken ct);
    Task<CreativeFrameworkResult> CreateFromReferenceAsync(Guid userId, CreateFromReferenceRequest request, CancellationToken ct);
    Task<IReadOnlyList<NovelSummary>> ListProjectsAsync(Guid userId, int page, int pageSize, int? fictionFormat = null);
    Task<NovelDetail?> GetProjectAsync(Guid userId, Guid novelId);
    Task<NovelBookProfile?> GetBookProfileAsync(Guid userId, Guid novelId, CancellationToken ct);
    Task<NovelDetail?> UpdateBookAsync(Guid userId, Guid novelId, UpdateNovelBookRequest request, CancellationToken ct);
    Task<bool> DeleteProjectAsync(Guid userId, Guid novelId);

    // 参考库
    Task<ReferenceDetail> CreateReferenceAsync(Guid userId, string title, Stream fileStream, string fileName, CancellationToken ct);
    Task<IReadOnlyList<ReferenceSummary>> ListReferencesAsync(Guid userId, int page, int pageSize);
    Task<ReferenceDetail?> GetReferenceAsync(Guid userId, Guid referenceId);
    Task<IReadOnlyList<ReferenceChapterItem>> GetReferenceChaptersAsync(Guid userId, Guid referenceId);
    Task<IReadOnlyList<ReferenceCharacterItem>> GetReferenceCharactersAsync(Guid userId, Guid referenceId);
    Task ParseReferenceLibraryAsync(Guid userId, Guid referenceId, CancellationToken ct);
    IAsyncEnumerable<AnalysisProgress> StreamParseReferenceLibraryAsync(Guid userId, Guid referenceId, CancellationToken ct, Guid? jobId = null);

    // 解析
    Task<ParseResult> ParseReferenceAsync(Guid userId, Guid novelId, CancellationToken ct);

    Task<CreativeFrameworkResult> GenerateCreativeFrameworkAsync(Guid userId, Guid novelId, CreativeFrameworkRequest request, CancellationToken ct);
    Task<ChapterConsistencyResult> CheckChapterConsistencyAsync(Guid userId, Guid novelId, Guid chapterId, CancellationToken ct);
    Task<ChapterConsistencyResult> GetChapterConsistencyResultAsync(Guid userId, Guid novelId, Guid chapterId, CancellationToken ct);
    Task<ChapterPolishResult> PolishChapterAsync(Guid userId, Guid novelId, Guid chapterId, PolishChapterRequest request, CancellationToken ct);
    Task<DetectTyposBatchResult> DetectTyposAsync(Guid userId, Guid novelId, DetectTyposRequest request, CancellationToken ct);
    Task<ApplyTypoFixesResult> ApplyTypoFixesAsync(Guid userId, Guid novelId, ApplyTypoFixesRequest request, CancellationToken ct);
    Task<CheckSensitiveWordsBatchResult> CheckSensitiveWordsAsync(
        Guid userId, Guid novelId, CheckSensitiveWordsRequest request, CancellationToken ct);
    Task<CheckSensitiveWordsBatchResult> CheckSensitiveWordsAsync(
        Guid userId, Guid novelId, CheckSensitiveWordsRequest request, ISensitiveWordCheckReporter? reporter, CancellationToken ct);
    Task<ApplySensitiveWordFixesResult> ApplySensitiveWordFixesAsync(
        Guid userId, Guid novelId, ApplySensitiveWordFixesRequest request, CancellationToken ct);

    // 角色
    Task<IReadOnlyList<NovelCharacterItem>> GenerateCharactersAsync(Guid userId, Guid novelId, CancellationToken ct);
    Task<IReadOnlyList<NovelCharacterItem>> GetCharactersAsync(Guid userId, Guid novelId);
    Task<IReadOnlyList<NovelCharacterItem>> SaveCharactersAsync(Guid userId, Guid novelId, SaveCharactersRequest request);
    Task<CharacterGraphData> GetCharacterGraphAsync(Guid userId, Guid novelId);
    Task<SyncCharactersFromChapterResult> SyncCharactersFromChapterAsync(Guid userId, Guid novelId, Guid chapterId, CancellationToken ct);
    Task<ReconcileCharactersFromContentResult> ReconcileCharactersFromContentAsync(
        Guid userId, Guid novelId, ReconcileCharactersFromContentRequest request, CancellationToken ct);

    // 章节
    Task<IReadOnlyList<NovelChapterItem>> GenerateChaptersAsync(Guid userId, Guid novelId, int chapterCount, int wordCountPerChapter, CancellationToken ct);
    Task<IReadOnlyList<NovelVolumeItem>> GenerateVolumePlanAsync(Guid userId, Guid novelId, GenerateVolumePlanRequest request, CancellationToken ct);
    Task<IReadOnlyList<NovelChapterItem>> GenerateVolumeChaptersAsync(Guid userId, Guid novelId, Guid volumeId, int wordCountPerChapter, CancellationToken ct);
    Task<IReadOnlyList<NovelVolumeItem>> GetVolumesAsync(Guid userId, Guid novelId);
    Task<string> GenerateVolumeSkillAsync(Guid userId, Guid novelId, Guid volumeId, CancellationToken ct);
    Task<IReadOnlyList<NovelChapterItem>> GetChaptersAsync(Guid userId, Guid novelId);
    Task<bool> DeleteChapterAsync(Guid userId, Guid novelId, Guid chapterId);
    Task<IReadOnlyList<NovelChapterItem>> RenormalizeVolumeChaptersAsync(Guid userId, Guid novelId, Guid volumeId);

    // 内容生成
    IAsyncEnumerable<string> StreamChapterContentAsync(Guid userId, Guid novelId, Guid chapterId, CancellationToken ct, Guid? jobId = null);
    Task GenerateShortStoryContentHeadlessAsync(Guid userId, Guid novelId, Guid chapterId, Guid? jobId, CancellationToken ct);
    Task<string> BuildShortStoryInteractionHeaderAsync(Guid userId, Guid novelId, Guid chapterId, CancellationToken ct);
    Task<ShortStoryQualityResult> ValidateShortStoryContentQualityAsync(Guid userId, Guid novelId, Guid chapterId, CancellationToken ct);
    Task<NovelContentItem?> GetChapterContentAsync(Guid userId, Guid novelId, Guid chapterId);

    // 流式 AI 操作（供 Hub 转发）
    IAsyncEnumerable<string> StreamCreativeFrameworkAsync(Guid userId, Guid novelId, CreativeFrameworkRequest request, CancellationToken ct, Guid? jobId = null);
    IAsyncEnumerable<string> StreamGenerateCharactersAsync(Guid userId, Guid novelId, CancellationToken ct, Guid? jobId = null);
    IAsyncEnumerable<VolumeChapterStreamUpdate> StreamGenerateVolumeChaptersAsync(
        Guid userId, Guid novelId, Guid volumeId, int wordCountPerChapter, CancellationToken ct, Guid? jobId = null);
    IAsyncEnumerable<string> StreamCheckChapterConsistencyAsync(Guid userId, Guid novelId, Guid chapterId, CancellationToken ct, Guid? jobId = null);
    IAsyncEnumerable<string> StreamPolishChapterAsync(Guid userId, Guid novelId, Guid chapterId, PolishChapterRequest request, CancellationToken ct, Guid? jobId = null);

    // 解析（流式）
    IAsyncEnumerable<AnalysisProgress> StreamParseReferenceAsync(Guid userId, Guid novelId, CancellationToken ct);

    // SKILL 管理
    Task<SkillDetail> GetSkillAsync(Guid userId, Guid novelId);
    Task<SkillDetail> UpdateSkillAsync(Guid userId, Guid novelId, SkillUpdateRequest request);
    Task<SkillDetail> CombineSkillsAsync(Guid userId, Guid novelId, SkillCombineRequest request);
    Task<SkillDetail> GenerateSkillFromKeywordsAsync(Guid userId, Guid novelId, string keywords, CancellationToken ct);

    // 章节 SKILL
    Task<string> GetChapterSkillAsync(Guid userId, Guid novelId, Guid chapterId, CancellationToken ct);
    Task<string> GenerateChapterSkillAsync(Guid userId, Guid novelId, Guid chapterId, CancellationToken ct);
    Task<string> UpdateChapterSkillAsync(Guid userId, Guid novelId, Guid chapterId, string content);

    // 发布
    Task<PublishResult> PublishAsync(Guid userId, Guid novelId, CancellationToken ct);
    Task<NovelExportResult> ExportAsync(Guid userId, Guid novelId, NovelExportRequest request, CancellationToken ct);
    Task<IReadOnlyList<NovelExportResult>> GetExportsAsync(Guid userId, Guid novelId);
    Task<NovelExportResult?> GetExportAsync(Guid userId, Guid novelId, Guid exportId);
    Task<NovelDailyGenerationStatsResult> GetDailyGenerationStatsAsync(Guid userId, int days, CancellationToken ct);
}

public sealed class NovelService : INovelService
{
    private const int VolumeChapterBatchSize = 10;
    private const int VolumeChapterBatchMaxRetries = 2;

    private readonly INovelStore _store;
    private readonly INovelOllamaService _ollama;
    private readonly INovelTextPreprocessor _preprocessor;
    private readonly INovelJobService _jobService;
    private readonly INovelWritingSettingsService _writingSettings;
    private readonly INovelSensitiveWordChecker _sensitiveWordChecker;
    private readonly IShortStorySkillService _shortStorySkillService;
    private readonly IHubUserContext _hubUserContext;
    private readonly NovelOptions _options;
    private readonly ILogger<NovelService> _logger;
    private readonly IServiceScopeFactory _scopeFactory;

    public NovelService(
        INovelStore store,
        INovelOllamaService ollama,
        INovelTextPreprocessor preprocessor,
        INovelJobService jobService,
        INovelWritingSettingsService writingSettings,
        INovelSensitiveWordChecker sensitiveWordChecker,
        IShortStorySkillService shortStorySkillService,
        IHubUserContext hubUserContext,
        IOptions<NovelOptions> options,
        ILogger<NovelService> logger,
        IServiceScopeFactory scopeFactory)
    {
        _store = store;
        _ollama = ollama;
        _preprocessor = preprocessor;
        _jobService = jobService;
        _writingSettings = writingSettings;
        _sensitiveWordChecker = sensitiveWordChecker;
        _shortStorySkillService = shortStorySkillService;
        _hubUserContext = hubUserContext;
        _options = options.Value;
        _logger = logger;
        _scopeFactory = scopeFactory;
    }

    private sealed record ReferenceParseCheckpoint(
        string Step,
        int AnalyzedCount,
        string? MergedProfilesJson,
        List<ReferenceProgressStep>? ProgressSteps = null);

    private sealed record ReferenceProgressStep(string Step, string Text);

    private static readonly JsonSerializerOptions _profileJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<NovelDetail> CreateProjectAsync(
        Guid userId, CreateNovelRequest request, Stream? fileStream, string? fileName, CancellationToken ct)
    {
        var novelId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        string? fileHash = null;
        var audienceGender = NormalizeAudienceGender(request.AudienceGender);

        // Save reference file
        if (fileStream is not null && !string.IsNullOrEmpty(fileName))
        {
            var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
            Directory.CreateDirectory(storageDir);

            var filePath = Path.Combine(storageDir, fileName);
            {
                await using var fs = File.Create(filePath);
                await fileStream.CopyToAsync(fs, ct);
                await fs.FlushAsync(ct);
            }
            // fs is disposed here, file is released
            fileHash = ComputeHash(filePath);
        }

        var entity = new NovelEntity
        {
            Id = novelId,
            UserId = userId,
            Title = request.Title,
            Genre = request.Genre,
            UserDescription = request.UserDescription,
            ReferenceFileName = fileName,
            ReferenceFileHash = fileHash,
            ProjectType = 0,
            ParseStatus = 0,
            Status = 0,
            AudienceGender = audienceGender,
            CreatedAt = now,
            UpdatedAt = now
        };

        await _store.CreateAsync(entity);
        return ToDetail(entity);
    }

    public async Task<NovelDetail> CreateFromBriefAsync(Guid userId, CreateFromBriefRequest request, CancellationToken ct)
    {
        var novelId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var audienceGender = NormalizeAudienceGender(request.AudienceGender);
        var audienceLabel = AudienceGenderLabel(audienceGender);
        var userDescription = $"【概要】{request.Overview}\n\n【风格】{request.Style}\n\n【受众】{audienceLabel}";

        var entity = new NovelEntity
        {
            Id = novelId,
            UserId = userId,
            Title = request.Title,
            Genre = request.Genre,
            UserDescription = userDescription,
            StylePreset = request.Style,
            ProjectType = 0,
            ParseStatus = 0,
            Status = 0,
            AudienceGender = audienceGender,
            CreatedAt = now,
            UpdatedAt = now
        };

        await _store.CreateAsync(entity);
        return ToDetail(entity);
    }

    public async Task<ShortStoryCreateResult> CreateShortStoryAsync(
        Guid userId, CreateShortStoryRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            throw new InvalidOperationException("标题不能为空。");
        if (string.IsNullOrWhiteSpace(request.Overview))
            throw new InvalidOperationException("概要不能为空。");

        var novelId = Guid.NewGuid();
        var chapterId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        Directory.CreateDirectory(storageDir);

        var tags = request.ContentTags is { Length: > 0 }
            ? string.Join(',', request.ContentTags.Select(t => t.Trim()).Where(t => t.Length > 0))
            : null;
        var audienceLabel = request.AudienceGender switch
        {
            1 => "男频",
            2 => "女频",
            3 => "通用",
            _ => "未指定"
        };
        var userDescription = $"【概要】{request.Overview.Trim()}\n\n【受众】{audienceLabel}"
            + (tags is not null ? $"\n\n【标签】{tags}" : string.Empty);

        var skillContent = await _shortStorySkillService.ResolveCombinedSkillContentAsync(
            userId, request.SkillIds?.ToList(), ct);
        var skillPath = Path.Combine(storageDir, "writing_skill.md");
        await File.WriteAllTextAsync(skillPath, skillContent, ct);

        var maxWordCount = Math.Clamp(request.MaxWordCount ?? 10000, 1000, 50000);

        var outlineMarkdown = $"""
# {request.Title.Trim()}

## 创作概要
{request.Overview.Trim()}

## 受众与标签
- 受众：{audienceLabel}
- 标签：{tags ?? "无"}
- 目标字数：约 {maxWordCount} 字（不少于 {(int)(maxWordCount * 0.75)} 字，不超过 {maxWordCount} 字）

## 结构要求
采用六步压缩结构：强钩子开篇 → 快铺背景 → 冲突升级 → 中段反转 → 高潮大反转 → 收束结局。开篇 150 字内抛出核心冲突。
""";
        var outlinePath = Path.Combine(storageDir, "outline.md");
        await File.WriteAllTextAsync(outlinePath, outlineMarkdown, ct);

        var entity = new NovelEntity
        {
            Id = novelId,
            UserId = userId,
            Title = request.Title.Trim(),
            Genre = request.Genre,
            UserDescription = userDescription,
            OutlineFilePath = outlinePath,
            SkillFilePath = skillPath,
            ProjectType = 0,
            FictionFormat = 1,
            AudienceGender = request.AudienceGender,
            ContentTags = tags,
            MaxWordCount = maxWordCount,
            ParseStatus = 0,
            Status = 3,
            SerialStatus = 0,
            CreatedAt = now,
            UpdatedAt = now
        };
        await _store.CreateAsync(entity);
        await EnsureBookProseConstraintsInSkillAsync(entity, ct);

        var chapter = new NovelChapterEntity
        {
            Id = chapterId,
            NovelId = novelId,
            ChapterNumber = 1,
            Title = "正文",
            Description = request.Overview.Trim(),
            Status = 0,
            WordCountTarget = entity.MaxWordCount,
            CreatedAt = now
        };
        await _store.AddChaptersAsync([chapter]);

        var chapterItem = new NovelChapterItem(
            chapter.Id, chapter.ChapterNumber, chapter.Title, chapter.Description, chapter.Status, chapter.WordCountTarget);
        return new ShortStoryCreateResult(novelId, chapterId, ToDetail(entity), chapterItem);
    }

    public async Task<IReadOnlyList<NovelSummary>> ListProjectsAsync(
        Guid userId, int page, int pageSize, int? fictionFormat = null)
    {
        var entities = await _store.ListByProjectTypeAsync(
            userId, 0, Math.Max(page, 1), Math.Clamp(pageSize, 1, 50), fictionFormat);
        var summaries = new List<NovelSummary>();
        foreach (var e in entities)
        {
            var chapters = await _store.GetChaptersAsync(e.Id);
            var characters = e.Status >= 2 && e.FictionFormat == 0
                ? await _store.GetCharactersAsync(e.Id)
                : [];
            var protagonist = ResolveProtagonist(characters);
            var totalWords = await ComputeTotalWordCountAsync(e.Id);
            summaries.Add(new NovelSummary(
                e.Id,
                e.Title,
                e.Genre,
                e.Status,
                e.SerialStatus,
                e.PublishMark,
                chapters.Count,
                chapters.Count(c => c.Status >= 1),
                protagonist?.Name,
                TruncatePreview(BuildSynopsis(e), 120),
                e.ProjectType,
                e.ParseStatus,
                e.FictionFormat,
                e.AudienceGender,
                e.ContentTags,
                e.MaxWordCount,
                totalWords,
                e.CoverImageUrl,
                e.CreatedAt,
                e.UpdatedAt));
        }
        return summaries;
    }

    public async Task<NovelBookProfile?> GetBookProfileAsync(Guid userId, Guid novelId, CancellationToken ct)
    {
        var entity = await _store.FindByIdAsync(userId, novelId);
        if (entity is null || entity.ProjectType != 0) return null;

        var storageDir = GetNovelStorageDir(novelId);
        var chapters = (await _store.GetChaptersAsync(novelId))
            .OrderBy(c => c.ChapterNumber)
            .Select(e => new NovelChapterItem(
                e.Id, e.ChapterNumber, e.Title, e.Description, e.Status, e.WordCountTarget))
            .ToList();
        var characters = entity.Status >= 2 ? await _store.GetCharactersAsync(novelId) : [];
        var protagonist = ResolveProtagonist(characters);

        var outlinePath = !string.IsNullOrWhiteSpace(entity.OutlineFilePath)
            ? entity.OutlineFilePath
            : Path.Combine(storageDir, "outline.md");
        var outlinePreview = TruncatePreview(await ReadFileSafeAsync(outlinePath, ct), 1200);
        var worldbuildingPreview = TruncatePreview(
            await ReadFileSafeAsync(Path.Combine(storageDir, "worldbuilding.md"), ct),
            1200);

        return new NovelBookProfile(
            entity.Id,
            entity.Title,
            entity.Genre,
            entity.Status,
            entity.SerialStatus,
            entity.PublishMark,
            chapters.Count,
            chapters.Count(c => c.Status >= 1),
            protagonist?.Name,
            TruncatePreview(BuildProtagonistDescription(protagonist), 400),
            BuildSynopsis(entity),
            outlinePreview,
            worldbuildingPreview,
            entity.FictionFormat,
            entity.AudienceGender,
            entity.ContentTags,
            entity.MaxWordCount,
            await ComputeTotalWordCountAsync(novelId),
            entity.CoverImageUrl,
            entity.CreatedAt,
            entity.UpdatedAt,
            entity.PublishedAt,
            chapters);
    }

    public async Task<NovelDetail?> UpdateBookAsync(
        Guid userId, Guid novelId, UpdateNovelBookRequest request, CancellationToken ct)
    {
        var entity = await _store.FindByIdAsync(userId, novelId);
        if (entity is null || entity.ProjectType != 0) return null;

        if (request.SerialStatus is int serialStatus)
        {
            if (serialStatus is not (0 or 1))
                throw new InvalidOperationException("连载状态无效，仅支持 0=连载中 或 1=已完结。");
            entity.SerialStatus = serialStatus;
        }

        if (request.PublishMark is int publishMark)
        {
            if (publishMark is not (0 or 1))
                throw new InvalidOperationException("发布标记无效，仅支持 0=未标记 或 1=已发布。");
            entity.PublishMark = publishMark;
        }

        if (request.AudienceGender is int audienceGender)
        {
            entity.AudienceGender = NormalizeAudienceGender(audienceGender);
        }

        entity.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(entity);
        return ToDetail(entity);
    }

    public async Task<NovelDetail?> GetProjectAsync(Guid userId, Guid novelId)
    {
        var entity = await _store.FindByIdAsync(userId, novelId);
        return entity is null ? null : ToDetail(entity);
    }

    public async Task<bool> DeleteProjectAsync(Guid userId, Guid novelId)
    {
        var novel = await _store.FindByIdAsync(userId, novelId);
        if (novel is null) return false;

        if (novel.ProjectType == 1)
        {
            var refDir = GetReferenceStorageDir(novelId);
            if (Directory.Exists(refDir))
            {
                Directory.Delete(refDir, true);
            }
        }
        else
        {
            var storageDir = GetNovelStorageDir(novelId);
            if (Directory.Exists(storageDir))
            {
                Directory.Delete(storageDir, true);
            }
        }

        return await _store.DeleteAsync(userId, novelId);
    }

    public async Task<ReferenceDetail> CreateReferenceAsync(
        Guid userId, string title, Stream fileStream, string fileName, CancellationToken ct)
    {
        var refId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var refDir = GetReferenceStorageDir(refId);
        Directory.CreateDirectory(refDir);

        var sourcePath = Path.Combine(refDir, "source.txt");
        await using (var fs = File.Create(sourcePath))
        {
            await fileStream.CopyToAsync(fs, ct);
            await fs.FlushAsync(ct);
        }
        var fileHash = ComputeHash(sourcePath);

        var entity = new NovelEntity
        {
            Id = refId,
            UserId = userId,
            Title = title,
            ReferenceFileName = "source.txt",
            ReferenceFileHash = fileHash,
            ProjectType = 1,
            ParseStatus = 0,
            Status = 0,
            CreatedAt = now,
            UpdatedAt = now
        };

        await _store.CreateAsync(entity);
        return await BuildReferenceDetailAsync(entity);
    }

    public async Task<IReadOnlyList<ReferenceSummary>> ListReferencesAsync(Guid userId, int page, int pageSize)
    {
        var entities = await _store.ListByProjectTypeAsync(userId, 1, Math.Max(page, 1), Math.Clamp(pageSize, 1, 50));
        var summaries = new List<ReferenceSummary>();
        foreach (var e in entities)
        {
            var chapters = await _store.GetReferenceChaptersAsync(e.Id);
            var characters = await _store.GetCharactersAsync(e.Id);
            summaries.Add(new ReferenceSummary(
                e.Id, e.Title, e.ParseStatus, chapters.Count, characters.Count,
                chapters.Count(c => c.IsSampled), e.CreatedAt, e.UpdatedAt));
        }
        return summaries;
    }

    public async Task<ReferenceDetail?> GetReferenceAsync(Guid userId, Guid referenceId)
    {
        var entity = await _store.FindByIdAsync(userId, referenceId);
        if (entity is null || entity.ProjectType != 1) return null;
        return await BuildReferenceDetailAsync(entity);
    }

    public async Task<IReadOnlyList<ReferenceChapterItem>> GetReferenceChaptersAsync(Guid userId, Guid referenceId)
    {
        _ = await _store.FindByIdAsync(userId, referenceId)
            ?? throw new InvalidOperationException("参考库不存在。");
        var chapters = await _store.GetReferenceChaptersAsync(referenceId);
        return chapters.Select(c => new ReferenceChapterItem(
            c.Id, c.ChapterNumber, c.Title, c.Summary, c.IsSampled, c.AnalyzedAt)).ToList();
    }

    public async Task<IReadOnlyList<ReferenceCharacterItem>> GetReferenceCharactersAsync(Guid userId, Guid referenceId)
    {
        _ = await _store.FindByIdAsync(userId, referenceId)
            ?? throw new InvalidOperationException("参考库不存在。");
        var characters = await _store.GetCharactersAsync(referenceId);
        var refDir = GetReferenceStorageDir(referenceId);
        var result = new List<ReferenceCharacterItem>();
        foreach (var c in characters)
        {
            var mdContent = c.MdFilePath is not null && File.Exists(c.MdFilePath)
                ? await File.ReadAllTextAsync(c.MdFilePath, CancellationToken.None)
                : null;
            var role = ResolveCharacterRole(c.Role, c.Description, c.Personality, c.PlotState, mdContent);
            var plotState = string.IsNullOrWhiteSpace(c.PlotState)
                ? ExtractCharacterMdField(mdContent, "当前剧情状态")
                : c.PlotState;
            result.Add(new ReferenceCharacterItem(
                c.Id, c.Name, c.Alias, role, c.Description, c.Personality,
                c.SpeakingStyle, c.HabitualActions, c.Relationships, plotState,
                mdContent, c.SortOrder));
        }
        return result;
    }

    public async Task ParseReferenceLibraryAsync(Guid userId, Guid referenceId, CancellationToken ct)
    {
        await foreach (var _ in StreamParseReferenceLibraryAsync(userId, referenceId, ct))
        {
            // consume pipeline
        }
    }

    public async IAsyncEnumerable<AnalysisProgress> StreamParseReferenceLibraryAsync(
        Guid userId, Guid referenceId,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct,
        Guid? jobId = null)
    {
        ReferenceParseCheckpoint? checkpoint = null;
        var progressSteps = new List<ReferenceProgressStep>();
        if (jobId.HasValue)
        {
            var existingJob = await _jobService.GetJobAsync(userId, jobId.Value, ct);
            if (existingJob?.CheckpointJson is not null)
            {
                checkpoint = JsonSerializer.Deserialize<ReferenceParseCheckpoint>(existingJob.CheckpointJson);
                if (checkpoint?.ProgressSteps is { Count: > 0 })
                {
                    progressSteps = checkpoint.ProgressSteps.ToList();
                }
            }
            await _jobService.MarkRunningAsync(userId, jobId.Value, ct);
        }

        AnalysisProgress TrackStep(string step, string text)
        {
            if (jobId.HasValue && step != "ai_stream")
            {
                progressSteps.Add(new ReferenceProgressStep(step, text));
            }
            return new AnalysisProgress(step, text);
        }

        async Task SaveCheckpointAsync(string step, int analyzedCount, List<CharacterProfileOllamaResult>? profiles)
        {
            if (!jobId.HasValue) return;
            var cp = new ReferenceParseCheckpoint(
                step,
                analyzedCount,
                profiles is null ? checkpoint?.MergedProfilesJson : JsonSerializer.Serialize(profiles),
                progressSteps);
            await _jobService.UpdateCheckpointAsync(userId, jobId.Value, JsonSerializer.Serialize(cp), ct);
            await _jobService.UpdateProgressAsync(userId, jobId.Value, EstimateReferenceProgress(step, analyzedCount), step, ct: ct);
        }

        var novel = await _store.FindByIdAsync(userId, referenceId)
            ?? throw new InvalidOperationException("参考库不存在。");
        if (novel.ProjectType != 1)
            throw new InvalidOperationException("该项目不是参考库。");

        var refDir = GetReferenceStorageDir(referenceId);
        var sourcePath = Path.Combine(refDir, novel.ReferenceFileName ?? "source.txt");
        if (!File.Exists(sourcePath))
            throw new InvalidOperationException("参考 TXT 文件不存在。");

        var resumeStep = checkpoint?.Step ?? "splitting";
        var startAnalyzed = checkpoint?.AnalyzedCount ?? 0;

        List<NovelReferenceChapterEntity> chapterEntities;
        List<NovelReferenceChapterEntity> sampledChapters;

        if (resumeStep is "chapter_analysis" or "character_merge" or "synthesizing")
        {
            chapterEntities = (await _store.GetReferenceChaptersAsync(referenceId)).ToList();
            sampledChapters = chapterEntities
                .Where(c => c.IsSampled)
                .OrderBy(c => c.ChapterNumber)
                .ToList();
            novel.ParseStatus = 2;
            novel.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateAsync(novel);
            yield return TrackStep("chapter_analysis", $"⏩ 从检查点恢复，已完成 {startAnalyzed}/{sampledChapters.Count} 章分析...");
        }
        else
        {
            novel.ParseStatus = 1;
            novel.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateAsync(novel);

            yield return TrackStep("splitting", "📑 正在按章节切割文本...");
            await SaveCheckpointAsync("splitting", 0, null);

            var rawText = await File.ReadAllTextAsync(sourcePath, ct);
            var splitResults = _preprocessor.SplitChapters(rawText, _options.FallbackChunkSize);

            yield return TrackStep("cleaning", $"🧹 正在清洗 {splitResults.Count} 章内容...");
            await SaveCheckpointAsync("cleaning", 0, null);

            await _store.ClearReferenceChaptersAsync(referenceId);
            await _store.ClearCharactersAsync(referenceId);
            await _store.ClearRelationsAsync(referenceId);

            Directory.CreateDirectory(Path.Combine(refDir, "chapters"));
            Directory.CreateDirectory(Path.Combine(refDir, "raw"));
            Directory.CreateDirectory(Path.Combine(refDir, "characters"));

            chapterEntities = new List<NovelReferenceChapterEntity>();
            foreach (var split in splitResults)
            {
                var cleaned = _preprocessor.CleanChapterContent(split.Content);
                var rawPath = Path.Combine(refDir, "raw", $"{split.ChapterNumber}.txt");
                var cleanPath = Path.Combine(refDir, "chapters", $"{split.ChapterNumber}.txt");
                await File.WriteAllTextAsync(rawPath, split.Content, ct);
                await File.WriteAllTextAsync(cleanPath, cleaned, ct);

                chapterEntities.Add(new NovelReferenceChapterEntity
                {
                    Id = Guid.NewGuid(),
                    NovelId = referenceId,
                    ChapterNumber = split.ChapterNumber,
                    Title = split.Title,
                    RawContent = split.Content,
                    CleanedContent = cleaned,
                    IsSampled = false,
                    CreatedAt = DateTime.UtcNow
                });
            }
            await _store.AddReferenceChaptersAsync(chapterEntities);

            yield return TrackStep("sampling", "🎯 正在标记采样章节...");
            await SaveCheckpointAsync("sampling", 0, null);

            var sampleNumbers = _preprocessor.ComputeSampleChapterNumbers(
                chapterEntities.Count,
                _options.SampleFirstChapterCount,
                _options.SampleInterval,
                _options.MaxChaptersToAnalyze);
            await _store.MarkReferenceChaptersSampledAsync(referenceId, sampleNumbers);

            sampledChapters = chapterEntities
                .Where(c => sampleNumbers.Contains(c.ChapterNumber))
                .OrderBy(c => c.ChapterNumber)
                .ToList();

            novel.ParseStatus = 2;
            novel.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateAsync(novel);
        }

        var mergedProfiles = new List<CharacterProfileOllamaResult>();
        if (!string.IsNullOrWhiteSpace(checkpoint?.MergedProfilesJson))
        {
            try
            {
                mergedProfiles = JsonSerializer.Deserialize<List<CharacterProfileOllamaResult>>(
                    checkpoint.MergedProfilesJson, _profileJsonOptions) ?? mergedProfiles;
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Failed to restore merged profiles from checkpoint");
            }
        }

        if (resumeStep is not ("character_merge" or "synthesizing"))
        {
            var analyzed = startAnalyzed;
            var chaptersToAnalyze = sampledChapters.Skip(startAnalyzed).ToList();
            var concurrency = Math.Clamp(_writingSettings.GetSettings().ChapterAnalysisConcurrency, 1, 8);
            var streamLiveChapterOutput = jobId.HasValue && concurrency == 1;

            if (streamLiveChapterOutput)
            {
                foreach (var chapter in chaptersToAnalyze)
                {
                    ct.ThrowIfCancellationRequested();
                    yield return TrackStep(
                        "chapter_analysis",
                        $"🔍 正在分析第 {chapter.ChapterNumber} 章（{analyzed + 1}/{sampledChapters.Count}）...");

                    var existingSummary = BuildCharacterProfilesSummary(mergedProfiles);
                    var raw = new StringBuilder();
                    await foreach (var chunk in _ollama.StreamAnalyzeChapterRawAsync(
                        chapter.CleanedContent ?? string.Empty,
                        chapter.ChapterNumber,
                        existingSummary,
                        ct))
                    {
                        raw.Append(chunk);
                        await _jobService.AppendStreamTextAsync(userId, jobId!.Value, chunk, ct);
                        yield return new AnalysisProgress("ai_stream", chunk, $"chapter_analysis:{chapter.ChapterNumber}");
                    }

                    ChapterAnalysisOllamaResult analysis;
                    var rawText = raw.ToString();
                    string? chapterRetryNotice = null;
                    if (string.IsNullOrWhiteSpace(rawText))
                    {
                        chapterRetryNotice = $"⚠️ 第 {chapter.ChapterNumber} 章流式响应为空，正在重试...";
                        analysis = await _ollama.AnalyzeChapterAsync(
                            chapter.CleanedContent ?? string.Empty,
                            chapter.ChapterNumber,
                            existingSummary,
                            ct);
                    }
                    else
                    {
                        try
                        {
                            analysis = _ollama.ParseChapterAnalysisResponse(rawText);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Chapter {N} streamed JSON invalid, falling back to sync analysis", chapter.ChapterNumber);
                            chapterRetryNotice = $"⚠️ 第 {chapter.ChapterNumber} 章 JSON 解析失败，正在重试...";
                            analysis = await _ollama.AnalyzeChapterAsync(
                                chapter.CleanedContent ?? string.Empty,
                                chapter.ChapterNumber,
                                existingSummary,
                                ct);
                        }
                    }

                    if (chapterRetryNotice is not null)
                    {
                        yield return TrackStep("chapter_analysis", chapterRetryNotice);
                    }

                    string? mergeText = null;
                    if (analysis.Characters.Count > 0 && mergedProfiles.Count > 0)
                    {
                        var mergeRaw = new StringBuilder();
                        await foreach (var chunk in _ollama.StreamMergeCharactersRawAsync(
                            mergedProfiles, analysis.Characters, ct))
                        {
                            mergeRaw.Append(chunk);
                            await _jobService.AppendStreamTextAsync(userId, jobId!.Value, chunk, ct);
                            yield return new AnalysisProgress("ai_stream", chunk, "character_merge");
                        }
                        mergeText = mergeRaw.ToString();
                    }

                    mergedProfiles = await ApplyChapterAnalysisResultAsync(
                        chapter, analysis, mergedProfiles, mergeText, ct);

                    analyzed++;
                    await SaveCheckpointAsync("chapter_analysis", analyzed, mergedProfiles);
                    yield return TrackStep(
                        "chapter_analysis",
                        $"✅ 已完成 {analyzed}/{sampledChapters.Count} 章采样分析");
                }
            }
            else
            {
                foreach (var batch in chaptersToAnalyze.Chunk(concurrency))
                {
                    ct.ThrowIfCancellationRequested();
                    var batchChapters = batch.ToList();
                    var rangeLabel = FormatChapterRange(batchChapters);

                    yield return TrackStep(
                        "chapter_analysis",
                        concurrency > 1
                            ? $"🔍 并发分析 {rangeLabel}（已完成 {analyzed}/{sampledChapters.Count}，并发×{concurrency}）..."
                            : $"🔍 正在分析 {rangeLabel}（{analyzed + 1}/{sampledChapters.Count}）...");

                    if (jobId.HasValue)
                    {
                        var header = concurrency > 1
                            ? $"▶ 并发×{concurrency} 分析 {rangeLabel}（已完成 {analyzed}/{sampledChapters.Count}）\n"
                            : $"▶ 分析 {rangeLabel}（{analyzed + 1}/{sampledChapters.Count}）\n";
                        await _jobService.AppendStreamTextAsync(userId, jobId.Value, header, ct);
                        yield return new AnalysisProgress("ai_stream", header, "chapter_analysis");
                    }

                    var existingSummary = BuildCharacterProfilesSummary(mergedProfiles);
                    var analysisTasks = batchChapters.Select(chapter =>
                        AnalyzeReferenceChapterAsync(chapter, existingSummary, ct)).ToList();
                    var batchResults = await Task.WhenAll(analysisTasks);

                    var orderedResults = batchChapters
                        .Zip(batchResults, (chapter, analysis) => (chapter, analysis))
                        .OrderBy(x => x.chapter.ChapterNumber);

                    foreach (var (chapter, analysis) in orderedResults)
                    {
                        mergedProfiles = await ApplyChapterAnalysisResultAsync(
                            chapter, analysis, mergedProfiles, null, ct);

                        if (jobId.HasValue)
                        {
                            var snippet = FormatChapterAnalysisStreamSnippet(chapter.ChapterNumber, analysis);
                            await _jobService.AppendStreamTextAsync(userId, jobId.Value, snippet, ct);
                            yield return new AnalysisProgress(
                                "ai_stream", snippet, $"chapter_analysis:{chapter.ChapterNumber}");
                        }
                    }

                    analyzed += batchChapters.Count;
                    await SaveCheckpointAsync("chapter_analysis", analyzed, mergedProfiles);
                    yield return TrackStep(
                        "chapter_analysis",
                        $"✅ 已完成 {analyzed}/{sampledChapters.Count} 章采样分析");
                }
            }
        }

        if (resumeStep is "character_merge" or "synthesizing" && mergedProfiles.Count == 0
            && !string.IsNullOrWhiteSpace(checkpoint?.MergedProfilesJson))
        {
            try
            {
                mergedProfiles = JsonSerializer.Deserialize<List<CharacterProfileOllamaResult>>(
                    checkpoint!.MergedProfilesJson!, _profileJsonOptions) ?? mergedProfiles;
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Failed to restore merged profiles for synthesize resume");
            }
        }

        if (resumeStep != "synthesizing")
        {
            yield return TrackStep("character_merge", "👥 正在生成人物库 MD 文件...");
            await SaveCheckpointAsync("character_merge", startAnalyzed, mergedProfiles);

            if (jobId.HasValue)
            {
                var mergeNotice = $"👥 正在写入 {mergedProfiles.Count} 个人物 MD 文件...\n";
                await _jobService.AppendStreamTextAsync(userId, jobId.Value, mergeNotice, ct);
                yield return new AnalysisProgress("ai_stream", mergeNotice, "character_merge");
            }

            Directory.CreateDirectory(Path.Combine(refDir, "characters"));
            await _store.ClearCharactersAsync(referenceId);
            var characterEntities = new List<NovelCharacterEntity>();
            foreach (var profile in mergedProfiles.OrderBy(p => p.SortOrder))
            {
                var normalized = NovelCharacterNormalizer.Normalize(profile);
                var role = ResolveCharacterRole(
                    normalized.Role, normalized.Description, normalized.Personality, normalized.PlotState, null);
                var profileForSave = string.IsNullOrWhiteSpace(role)
                    ? normalized
                    : normalized with { Role = role! };

                var slug = SanitizeFileName(profileForSave.Name);
                var mdPath = Path.Combine(refDir, "characters", $"{slug}.md");
                var mdContent = BuildCharacterMarkdown(profileForSave);
                await File.WriteAllTextAsync(mdPath, mdContent, ct);

                characterEntities.Add(new NovelCharacterEntity
                {
                    Id = Guid.NewGuid(),
                    NovelId = referenceId,
                    Name = profileForSave.Name,
                    Alias = profileForSave.Alias,
                    Role = profileForSave.Role,
                    Description = profileForSave.Description,
                    Personality = profileForSave.Personality,
                    Backstory = profileForSave.Backstory,
                    Appearance = profileForSave.Appearance,
                    Goal = profileForSave.Goal,
                    SpeakingStyle = profileForSave.SpeakingStyle,
                    HabitualActions = profileForSave.HabitualActions,
                    Relationships = profileForSave.Relationships,
                    PlotState = profileForSave.PlotState,
                    MdFilePath = mdPath,
                    IsFromReference = true,
                    SortOrder = profileForSave.SortOrder,
                    CreatedAt = DateTime.UtcNow
                });
            }
            if (characterEntities.Count > 0)
            {
                await _store.AddCharactersAsync(characterEntities);
            }
            else
            {
                _logger.LogWarning(
                    "Reference {ReferenceId} parse produced no character profiles after {Count} chapter analyses",
                    referenceId, sampledChapters.Count);
                yield return TrackStep("character_merge", "⚠️ 未提取到人物档案，请检查模型输出或重试解析。");
            }
        }

        if (resumeStep == "synthesizing")
        {
            yield return TrackStep("synthesizing", "⏩ 从检查点恢复，继续推理世界观与全书大纲...");
        }
        else
        {
            yield return TrackStep("synthesizing", "🌍 正在推理世界观与全书大纲...");
        }

        await SaveCheckpointAsync("synthesizing", sampledChapters.Count, mergedProfiles);

            var summaries = (await _store.GetReferenceChaptersAsync(referenceId))
                .Where(c => !string.IsNullOrWhiteSpace(c.Summary))
                .Select(c => (c.ChapterNumber, c.Summary!))
                .ToList();

            var allCharacterMd = new StringBuilder();
            var chars = await _store.GetCharactersAsync(referenceId);
            foreach (var c in chars)
            {
                if (c.MdFilePath is not null && File.Exists(c.MdFilePath))
                {
                    allCharacterMd.AppendLine(await File.ReadAllTextAsync(c.MdFilePath, ct));
                    allCharacterMd.AppendLine();
                    allCharacterMd.AppendLine("---");
                    allCharacterMd.AppendLine();
                }
            }

            var userDescription = novel.UserDescription ?? "请分析参考小说结构与世界观。";
            SynthesizeReferenceOllamaResult synthesized;
            if (jobId.HasValue)
            {
                var synthRaw = new StringBuilder();
                await foreach (var chunk in _ollama.StreamSynthesizeReferenceRawAsync(
                    summaries, allCharacterMd.ToString(), userDescription, ct))
                {
                    synthRaw.Append(chunk);
                    await _jobService.AppendStreamTextAsync(userId, jobId.Value, chunk, ct);
                    yield return new AnalysisProgress("ai_stream", chunk, "synthesize_reference");
                }

                var synthText = synthRaw.ToString();
                string? synthRetryNotice = null;
                if (string.IsNullOrWhiteSpace(synthText))
                {
                    _logger.LogWarning("Synthesize stream empty, falling back to sync call");
                    synthRetryNotice = "⚠️ 流式响应为空，正在重试世界观推理...";
                    synthesized = await _ollama.SynthesizeReferenceAsync(
                        summaries, allCharacterMd.ToString(), userDescription, ct);
                }
                else
                {
                    try
                    {
                        synthesized = _ollama.ParseSynthesizeReferenceResponse(synthText);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Synthesize streamed JSON invalid, falling back to sync call");
                        synthRetryNotice = "⚠️ JSON 解析失败，正在重试世界观推理...";
                        synthesized = await _ollama.SynthesizeReferenceAsync(
                            summaries, allCharacterMd.ToString(), userDescription, ct);
                    }
                }

                if (synthRetryNotice is not null)
                {
                    yield return TrackStep("synthesizing", synthRetryNotice);
                }
            }
            else
            {
                synthesized = await _ollama.SynthesizeReferenceAsync(
                    summaries, allCharacterMd.ToString(), userDescription, ct);
            }

            await File.WriteAllTextAsync(Path.Combine(refDir, "outline.md"), synthesized.OutlineMarkdown, ct);
            await File.WriteAllTextAsync(Path.Combine(refDir, "worldbuilding.md"), synthesized.WorldbuildingMarkdown, ct);
            await File.WriteAllTextAsync(Path.Combine(refDir, "analysis.md"), synthesized.AnalysisMarkdown, ct);
            await File.WriteAllTextAsync(Path.Combine(refDir, "writing_skill.md"), synthesized.SkillMarkdown, ct);

            novel.OutlineFilePath = Path.Combine(refDir, "outline.md");
            novel.SkillFilePath = Path.Combine(refDir, "writing_skill.md");
            novel.ParseStatus = 3;
            novel.Status = 1;
            novel.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateAsync(novel);

            await _store.UpsertAnalysisAsync(new NovelAnalysisEntity
            {
                Id = Guid.NewGuid(),
                NovelId = referenceId,
                BookOutline = synthesized.OutlineMarkdown,
                Worldbuilding = synthesized.WorldbuildingMarkdown,
                StyleFeatures = synthesized.StyleAnalysis,
                PlotPacing = synthesized.StructureAnalysis,
                AnalysisMarkdown = synthesized.AnalysisMarkdown,
                CreatedAt = DateTime.UtcNow
            });

        if (jobId.HasValue)
        {
            await _jobService.MarkCompletedAsync(userId, jobId.Value, ct);
        }

        yield return TrackStep("complete", "✅ 参考库解析完成！");
    }

    public async Task<CreativeFrameworkResult> CreateFromReferenceAsync(
        Guid userId, CreateFromReferenceRequest request, CancellationToken ct)
    {
        var reference = await _store.FindByIdAsync(userId, request.ReferenceId)
            ?? throw new InvalidOperationException("参考库不存在。");
        if (reference.ProjectType != 1 || reference.ParseStatus != 3)
            throw new InvalidOperationException("参考库尚未完成解析。");

        var novelId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var refDir = GetReferenceStorageDir(request.ReferenceId);

        var entity = new NovelEntity
        {
            Id = novelId,
            UserId = userId,
            Title = request.NewTitle ?? $"二创：{reference.Title}",
            UserDescription = request.CreativeBrief ?? reference.UserDescription,
            SourceReferenceId = request.ReferenceId,
            ProjectType = 0,
            ParseStatus = 0,
            Status = 0,
            AudienceGender = NormalizeAudienceGender(request.AudienceGender),
            CreatedAt = now,
            UpdatedAt = now
        };
        await _store.CreateAsync(entity);

        var analysisMarkdown = await ReadFileSafeAsync(Path.Combine(refDir, "analysis.md"), ct);
        if (IsMissingContent(analysisMarkdown))
        {
            analysisMarkdown = string.Empty;
        }
        var clampedCount = Math.Clamp(request.ChapterCount, 1, _options.MaxChapterCount);
        var wordCount = Math.Max(request.WordCountPerChapter, 500);

        var framework = await _ollama.GenerateCreativeFrameworkAsync(
            analysisMarkdown,
            reference.UserDescription ?? BuildCreativeUserDescription(entity, HasReferenceContext(analysisMarkdown)),
            request.CreativeBrief ?? "请进行世界观二创，更名人物与势力，保留结构与节奏。",
            clampedCount,
            wordCount,
            entity.AudienceGender,
            ct);

        if (!string.IsNullOrWhiteSpace(framework.NewTitle))
        {
            entity.Title = framework.NewTitle;
        }
        else if (!string.IsNullOrWhiteSpace(request.NewTitle))
        {
            entity.Title = request.NewTitle;
        }

        var storageDir = GetNovelStorageDir(novelId);
        Directory.CreateDirectory(storageDir);
        Directory.CreateDirectory(Path.Combine(storageDir, "characters"));

        await File.WriteAllTextAsync(Path.Combine(storageDir, "outline.md"), framework.OutlineMarkdown, ct);
        await File.WriteAllTextAsync(Path.Combine(storageDir, "worldbuilding.md"), framework.WorldbuildingMarkdown, ct);
        await File.WriteAllTextAsync(Path.Combine(storageDir, "character_setting.md"), framework.CharacterMarkdown, ct);
        await File.WriteAllTextAsync(Path.Combine(storageDir, "creative_framework.md"), framework.FrameworkMarkdown, ct);
        await File.WriteAllTextAsync(Path.Combine(storageDir, "writing_skill.md"), framework.FrameworkMarkdown, ct);

        entity.OutlineFilePath = Path.Combine(storageDir, "outline.md");
        entity.SkillFilePath = Path.Combine(storageDir, "writing_skill.md");
        entity.Status = 3;
        entity.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(entity);

        var chapterEntities = framework.Chapters
            .OrderBy(c => c.ChapterNumber)
            .Take(clampedCount)
            .Select((c, index) => new NovelChapterEntity
            {
                Id = Guid.NewGuid(),
                NovelId = novelId,
                ChapterNumber = c.ChapterNumber > 0 ? c.ChapterNumber : index + 1,
                Title = c.Title,
                Description = c.Description,
                Status = 0,
                WordCountTarget = wordCount,
                SortOrder = c.ChapterNumber > 0 ? c.ChapterNumber : index + 1,
                CreatedAt = DateTime.UtcNow
            }).ToList();

        if (chapterEntities.Count > 0)
        {
            await _store.AddChaptersAsync(chapterEntities);
        }

        await _store.ClearCharactersAsync(novelId);
        var characters = await _ollama.GenerateCharactersAsync(
            framework.OutlineMarkdown + "\n\n" + framework.CharacterMarkdown,
            framework.FrameworkMarkdown,
            ct);

        var characterEntities = characters.Select(c =>
        {
            var normalized = NovelCharacterNormalizer.Normalize(c);
            var slug = SanitizeFileName(normalized.Name);
            var mdPath = Path.Combine(storageDir, "characters", $"{slug}.md");
            var md = BuildCharacterMarkdown(new CharacterProfileOllamaResult(
                normalized.Name, normalized.Alias, normalized.Role, normalized.Description, normalized.Personality,
                normalized.Backstory, normalized.Appearance, normalized.Goal, string.Empty, string.Empty,
                string.Empty, string.Empty, normalized.SortOrder));
            File.WriteAllText(mdPath, md);
            return new NovelCharacterEntity
            {
                Id = Guid.NewGuid(),
                NovelId = novelId,
                Name = normalized.Name,
                Alias = normalized.Alias,
                Role = normalized.Role,
                Description = normalized.Description,
                Personality = normalized.Personality,
                Backstory = normalized.Backstory,
                Appearance = normalized.Appearance,
                Goal = normalized.Goal,
                MdFilePath = mdPath,
                IsFromReference = false,
                SortOrder = c.SortOrder,
                CreatedAt = DateTime.UtcNow
            };
        }).ToList();

        if (characterEntities.Count > 0)
        {
            await _store.AddCharactersAsync(characterEntities);
        }

        var chapters = chapterEntities.Select(e => new NovelChapterItem(
            e.Id, e.ChapterNumber, e.Title, e.Description, e.Status, e.WordCountTarget)).ToList();

        return new CreativeFrameworkResult(
            framework.OutlineMarkdown,
            framework.WorldbuildingMarkdown,
            framework.CharacterMarkdown,
            framework.FrameworkMarkdown,
            chapters,
            entity.Title,
            novelId);
    }

    public async Task<ParseResult> ParseReferenceAsync(Guid userId, Guid novelId, CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        // Read reference file
        string referenceText;
        if (!string.IsNullOrEmpty(novel.ReferenceFileName))
        {
            var filePath = Path.Combine(_options.StorageRoot, novelId.ToString(), novel.ReferenceFileName);
            referenceText = File.Exists(filePath)
                ? await File.ReadAllTextAsync(filePath, ct)
                : "(无参考文件)";
        }
        else
        {
            referenceText = "(无参考文件)";
        }

        var userDescription = novel.UserDescription ?? "请根据参考小说风格，创作一篇同类型原创小说。";

        var result = await _ollama.ParseReferenceAsync(referenceText, userDescription, ct);

        // Save outline + skill to storage
        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        Directory.CreateDirectory(storageDir);

        var outlinePath = Path.Combine(storageDir, "outline.md");
        await File.WriteAllTextAsync(outlinePath, result.OutlineMarkdown, ct);

        var skillPath = Path.Combine(storageDir, "writing_skill.md");
        await File.WriteAllTextAsync(skillPath, result.SkillMarkdown, ct);

        var analysisPath = Path.Combine(storageDir, "analysis.md");
        await File.WriteAllTextAsync(analysisPath, result.AnalysisMarkdown, ct);
        await _store.UpsertAnalysisAsync(new NovelAnalysisEntity
        {
            Id = Guid.NewGuid(),
            NovelId = novelId,
            BookOutline = result.OutlineMarkdown,
            StyleFeatures = result.StyleAnalysis,
            PlotPacing = result.StructureAnalysis,
            AnalysisMarkdown = result.AnalysisMarkdown,
            CreatedAt = DateTime.UtcNow
        });

        // Update novel record
        novel.OutlineFilePath = outlinePath;
        novel.SkillFilePath = skillPath;
        novel.Status = 1;
        novel.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(novel);

        return new ParseResult(
            result.StyleAnalysis,
            result.StructureAnalysis,
            result.OutlineMarkdown,
            result.SkillMarkdown,
            result.AnalysisMarkdown);
    }

    public async Task<CreativeFrameworkResult> GenerateCreativeFrameworkAsync(
        Guid userId, Guid novelId, CreativeFrameworkRequest request, CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        var analysisMarkdown = await GetOptionalReferenceAnalysisAsync(novel, GetNovelStorageDir(novelId), ct) ?? string.Empty;
        var clampedCount = Math.Clamp(request.ChapterCount, 1, _options.MaxChapterCount);
        var wordCount = Math.Max(request.WordCountPerChapter, 500);
        var framework = await _ollama.GenerateCreativeFrameworkAsync(
            analysisMarkdown,
            BuildCreativeUserDescription(novel, HasReferenceContext(analysisMarkdown)),
            request.CreativeBrief,
            clampedCount,
            wordCount,
            novel.AudienceGender,
            ct);

        Directory.CreateDirectory(storageDir);
        var outlinePath = Path.Combine(storageDir, "outline.md");
        var worldPath = Path.Combine(storageDir, "worldbuilding.md");
        var characterPath = Path.Combine(storageDir, "character_setting.md");
        var frameworkPath = Path.Combine(storageDir, "creative_framework.md");
        var skillPath = Path.Combine(storageDir, "writing_skill.md");

        await File.WriteAllTextAsync(outlinePath, framework.OutlineMarkdown, ct);
        await File.WriteAllTextAsync(worldPath, framework.WorldbuildingMarkdown, ct);
        await File.WriteAllTextAsync(characterPath, framework.CharacterMarkdown, ct);
        await File.WriteAllTextAsync(frameworkPath, framework.FrameworkMarkdown, ct);
        await File.WriteAllTextAsync(skillPath, framework.FrameworkMarkdown, ct);

        novel.OutlineFilePath = outlinePath;
        novel.SkillFilePath = skillPath;
        novel.Status = 3;
        novel.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(novel);

        var chapterEntities = framework.Chapters
            .OrderBy(c => c.ChapterNumber)
            .Take(clampedCount)
            .Select((c, index) => new NovelChapterEntity
            {
                Id = Guid.NewGuid(),
                NovelId = novelId,
                ChapterNumber = c.ChapterNumber > 0 ? c.ChapterNumber : index + 1,
                Title = c.Title,
                Description = c.Description,
                Status = 0,
                WordCountTarget = wordCount,
                SortOrder = c.ChapterNumber > 0 ? c.ChapterNumber : index + 1,
                CreatedAt = DateTime.UtcNow
            }).ToList();

        if (chapterEntities.Count > 0)
        {
            await _store.AddChaptersAsync(chapterEntities);
        }

        var chapters = chapterEntities.Select(e => new NovelChapterItem(
            e.Id, e.ChapterNumber, e.Title, e.Description, e.Status, e.WordCountTarget)).ToList();

        return new CreativeFrameworkResult(
            framework.OutlineMarkdown,
            framework.WorldbuildingMarkdown,
            framework.CharacterMarkdown,
            framework.FrameworkMarkdown,
            chapters,
            framework.NewTitle);
    }

    public async Task<ChapterConsistencyResult> CheckChapterConsistencyAsync(
        Guid userId, Guid novelId, Guid chapterId, CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        var content = await _store.GetContentAsync(novelId, chapterId)
            ?? throw new InvalidOperationException("章节正文不存在。");

        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        var outline = await ReadFileSafeAsync(novel.OutlineFilePath, ct);
        var world = await ReadFileSafeAsync(Path.Combine(storageDir, "worldbuilding.md"), ct);
        var characters = await ReadFileSafeAsync(Path.Combine(storageDir, "character_setting.md"), ct);
        var previous = await BuildPreviousChaptersAsync(novelId, chapterId, 1200, ct);
        var report = await _ollama.CheckChapterConsistencyAsync(outline, world, characters, previous, content.Content ?? string.Empty, ct);

        await File.WriteAllTextAsync(Path.Combine(storageDir, $"consistency_{chapterId}.md"), report, ct);
        var passed = !report.Contains("需修正", StringComparison.OrdinalIgnoreCase)
            && !report.Contains("不通过", StringComparison.OrdinalIgnoreCase);
        return new ChapterConsistencyResult(passed, report);
    }

    public async Task<ChapterConsistencyResult> GetChapterConsistencyResultAsync(
        Guid userId, Guid novelId, Guid chapterId, CancellationToken ct)
    {
        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        var reportPath = Path.Combine(storageDir, $"consistency_{chapterId}.md");
        if (File.Exists(reportPath))
        {
            var existing = await File.ReadAllTextAsync(reportPath, ct);
            if (!IsFallbackConsistencyReport(existing) && !string.IsNullOrWhiteSpace(existing))
            {
                var passed = !existing.Contains("需修正", StringComparison.OrdinalIgnoreCase)
                    && !existing.Contains("不通过", StringComparison.OrdinalIgnoreCase);
                return new ChapterConsistencyResult(passed, existing);
            }
        }

        return await CheckChapterConsistencyAsync(userId, novelId, chapterId, ct);
    }

    public async Task<ChapterPolishResult> PolishChapterAsync(
        Guid userId, Guid novelId, Guid chapterId, PolishChapterRequest request, CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        if (novel.FictionFormat == 1)
        {
            chapterId = await EnsureSingleShortStoryChapterAsync(userId, novel, ct);
        }

        var content = await _store.GetContentAsync(novelId, chapterId)
            ?? throw new InvalidOperationException("章节正文不存在。");
        var chapters = await _store.GetChaptersAsync(novelId);
        var chapter = chapters.FirstOrDefault(c => c.Id == chapterId)
            ?? throw new InvalidOperationException("章节不存在。");

        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        var reportPath = Path.Combine(storageDir, $"consistency_{chapterId}.md");
        var report = File.Exists(reportPath)
            ? await File.ReadAllTextAsync(reportPath, ct)
            : string.Empty;
        if (IsFallbackConsistencyReport(report))
        {
            report = (await CheckChapterConsistencyAsync(userId, novelId, chapterId, ct)).ReportMarkdown;
        }
        else if (string.IsNullOrWhiteSpace(report))
        {
            report = (await CheckChapterConsistencyAsync(userId, novelId, chapterId, ct)).ReportMarkdown;
        }
        var skill = await ReadFileSafeAsync(novel.SkillFilePath, ct);
        string polished;
        if (novel.FictionFormat == 1)
        {
            var maxWords = novel.MaxWordCount > 0 ? novel.MaxWordCount : 10000;
            var referenceWords = FanqieContentFormatter.CountWords(content.Content ?? string.Empty);
            polished = TruncateToMaxWords(
                _ollama.CleanGeneratedContent(await _ollama.PolishShortStoryAsync(
                    content.Content ?? string.Empty,
                    skill,
                    maxWords,
                    referenceWords,
                    request.PolishInstruction,
                    ct)),
                maxWords);
        }
        else
        {
            var minWordCount = Math.Max(request.MinWordCount ?? chapter.WordCountTarget, chapter.WordCountTarget);
            polished = _ollama.CleanGeneratedContent(
                await _ollama.PolishChapterAsync(content.Content ?? string.Empty, skill, report, minWordCount, request.PolishInstruction, ct));
        }

        content.Content = polished;
        content.TokenCount = polished.Length / 2;
        content.AiModel = _options.AnalysisModel;
        content.UpdatedAt = DateTime.UtcNow;
        await _store.UpsertContentAsync(content);
        await _store.UpdateChapterStatusAsync(userId, chapterId, 2);

        if (novel.FictionFormat != 1)
        {
            ScheduleCharacterSyncFromChapter(userId, novelId, chapterId, "polish");
        }

        return new ChapterPolishResult(chapterId, polished, CountCjkLikeWords(polished), report);
    }

    public async Task<DetectTyposBatchResult> DetectTyposAsync(
        Guid userId, Guid novelId, DetectTyposRequest request, CancellationToken ct)
    {
        _ = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        if (request.ChapterIds is null || request.ChapterIds.Count == 0)
            throw new InvalidOperationException("请至少选择一章。");

        var chapters = (await _store.GetChaptersAsync(novelId))
            .Where(c => request.ChapterIds.Contains(c.Id))
            .OrderBy(c => c.ChapterNumber)
            .ToList();

        if (chapters.Count == 0)
            throw new InvalidOperationException("未选择有效章节。");

        if (chapters.Any(c => c.Status < 1))
            throw new InvalidOperationException("仅可识别已生成正文的章节。");

        var results = new List<ChapterTypoResult>();
        var total = 0;

        foreach (var chapter in chapters)
        {
            var content = await _store.GetContentAsync(novelId, chapter.Id)
                ?? throw new InvalidOperationException($"第{chapter.ChapterNumber}章正文不存在。");

            var detected = await _ollama.DetectTyposAsync(content.Content ?? string.Empty, ct);
            var typos = detected.Select(t => new TypoSuggestionItem(
                Guid.NewGuid(),
                t.Original,
                t.Suggestion,
                t.Reason,
                t.ContextSnippet)).ToList();

            total += typos.Count;
            results.Add(new ChapterTypoResult(
                chapter.Id,
                chapter.ChapterNumber,
                chapter.Title,
                typos));
        }

        return new DetectTyposBatchResult(results, total);
    }

    public async Task<ApplyTypoFixesResult> ApplyTypoFixesAsync(
        Guid userId, Guid novelId, ApplyTypoFixesRequest request, CancellationToken ct)
    {
        _ = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        if (request.Fixes is null || request.Fixes.Count == 0)
            throw new InvalidOperationException("未选择任何替换项。");

        var accepted = request.Fixes.Where(f => f.Accept).ToList();
        if (accepted.Count == 0)
            throw new InvalidOperationException("请至少勾选一项要替换的错别字。");

        var chapterIds = accepted.Select(f => f.ChapterId).Distinct().ToList();
        var chapters = (await _store.GetChaptersAsync(novelId))
            .Where(c => chapterIds.Contains(c.Id))
            .ToDictionary(c => c.Id);

        var grouped = accepted.GroupBy(f => f.ChapterId);
        var applyResults = new List<ChapterTypoApplyResult>();
        var totalApplied = 0;

        foreach (var group in grouped)
        {
            if (!chapters.ContainsKey(group.Key))
                continue;

            var contentEntity = await _store.GetContentAsync(novelId, group.Key)
                ?? throw new InvalidOperationException("章节正文不存在。");

            var text = contentEntity.Content ?? string.Empty;
            var applied = 0;
            var skipped = 0;

            foreach (var fix in group)
            {
                if (TryApplyTypoFix(ref text, fix))
                {
                    applied += 1;
                    totalApplied += 1;
                }
                else skipped += 1;
            }

            if (applied > 0)
            {
                contentEntity.Content = text;
                contentEntity.TokenCount = text.Length / 2;
                contentEntity.UpdatedAt = DateTime.UtcNow;
                await _store.UpsertContentAsync(contentEntity);
            }

            applyResults.Add(new ChapterTypoApplyResult(group.Key, applied, skipped, applied > 0 ? text : null));
        }

        return new ApplyTypoFixesResult(applyResults, totalApplied);
    }

    public async Task<CheckSensitiveWordsBatchResult> CheckSensitiveWordsAsync(
        Guid userId, Guid novelId, CheckSensitiveWordsRequest request, CancellationToken ct)
        => await CheckSensitiveWordsAsync(userId, novelId, request, null, ct);

    public async Task<CheckSensitiveWordsBatchResult> CheckSensitiveWordsAsync(
        Guid userId, Guid novelId, CheckSensitiveWordsRequest request, ISensitiveWordCheckReporter? reporter, CancellationToken ct)
    {
        _ = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        if (request.ChapterIds is null || request.ChapterIds.Count == 0)
            throw new InvalidOperationException("请至少选择一章。");

        var chapters = (await _store.GetChaptersAsync(novelId))
            .Where(c => request.ChapterIds.Contains(c.Id))
            .OrderBy(c => c.ChapterNumber)
            .ToList();

        if (chapters.Count == 0)
            throw new InvalidOperationException("未选择有效章节。");

        if (chapters.Any(c => c.Status < 1))
            throw new InvalidOperationException("仅可校验已生成正文的章节。");

        var results = new List<ChapterSensitiveWordResult>();
        var total = 0;
        var totalChapters = chapters.Count;

        for (var i = 0; i < chapters.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var chapter = chapters[i];
            if (reporter is not null)
            {
                await reporter.OnChapterStartAsync(
                    i + 1,
                    totalChapters,
                    new ChapterSensitiveWordResult(chapter.Id, chapter.ChapterNumber, chapter.Title, []),
                    ct);
            }

            var chapterResult = await CheckSensitiveWordsSingleChapterAsync(
                novelId, chapter, request, reporter, ct);
            total += chapterResult.Hits.Count;
            results.Add(chapterResult);

            if (reporter is not null)
                await reporter.OnChapterDoneAsync(chapterResult, ct);
        }

        return new CheckSensitiveWordsBatchResult(results, total, _sensitiveWordChecker.GetCatalogInfo());
    }

    private async Task<ChapterSensitiveWordResult> CheckSensitiveWordsSingleChapterAsync(
        Guid novelId,
        NovelChapterEntity chapter,
        CheckSensitiveWordsRequest request,
        ISensitiveWordCheckReporter? reporter,
        CancellationToken ct)
    {
        var content = await _store.GetContentAsync(novelId, chapter.Id)
            ?? throw new InvalidOperationException($"第{chapter.ChapterNumber}章正文不存在。");

        var text = content.Content ?? string.Empty;

        if (reporter is not null)
            await reporter.OnPhaseAsync(chapter.ChapterNumber, "词库扫描", ct);

        var hits = _sensitiveWordChecker.Scan(text);

        if (request.UseAiDetection)
        {
            if (reporter is not null)
                await reporter.OnPhaseAsync(chapter.ChapterNumber, "AI 补充检测", ct);

            Func<string, Task>? onDetectStream = reporter is null
                ? null
                : chunk => reporter.OnAiStreamAsync("sensitive_detect", chunk, ct);

            var supplement = await _ollama.DetectSensitiveWordsSupplementAsync(
                text, hits, _sensitiveWordChecker.GetCatalogInfo(), ct, onDetectStream);
            if (reporter is not null)
                await reporter.OnAiStreamDoneAsync("sensitive_detect", ct);
            if (supplement.Count > 0)
                hits = MergeSensitiveHits(hits, supplement);
        }

        if (reporter is not null)
            await reporter.OnPhaseAsync(chapter.ChapterNumber, hits.Count > 0 ? "AI 生成替换建议" : "无敏感词", ct);

        Func<string, Task>? onReplaceStream = reporter is null
            ? null
            : chunk => reporter.OnAiStreamAsync("sensitive_replace", chunk, ct);

        var enrichedHits = await EnrichSensitiveWordHitsAsync(
            text, hits, request.UseAiReplacement, onReplaceStream, ct);

        if (reporter is not null && request.UseAiReplacement && hits.Count > 0)
            await reporter.OnAiStreamDoneAsync("sensitive_replace", ct);

        return new ChapterSensitiveWordResult(
            chapter.Id,
            chapter.ChapterNumber,
            chapter.Title,
            enrichedHits);
    }

    public async Task<ApplySensitiveWordFixesResult> ApplySensitiveWordFixesAsync(
        Guid userId, Guid novelId, ApplySensitiveWordFixesRequest request, CancellationToken ct)
    {
        _ = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        if (request.Fixes is null || request.Fixes.Count == 0)
            throw new InvalidOperationException("未选择任何替换项。");

        var accepted = request.Fixes.Where(f => f.Accept).ToList();
        if (accepted.Count == 0)
            throw new InvalidOperationException("请至少勾选一项要替换的敏感词。");

        var chapterIds = accepted.Select(f => f.ChapterId).Distinct().ToList();
        var chapters = (await _store.GetChaptersAsync(novelId))
            .Where(c => chapterIds.Contains(c.Id))
            .ToDictionary(c => c.Id);

        var grouped = accepted.GroupBy(f => f.ChapterId);
        var applyResults = new List<ChapterSensitiveWordApplyResult>();
        var totalApplied = 0;
        var totalSkipped = 0;
        var totalRemaining = 0;

        foreach (var group in grouped)
        {
            if (!chapters.ContainsKey(group.Key))
                continue;

            var contentEntity = await _store.GetContentAsync(novelId, group.Key)
                ?? throw new InvalidOperationException("章节正文不存在。");

            var text = contentEntity.Content ?? string.Empty;
            var applied = 0;
            var skipped = 0;

            foreach (var fix in group.OrderByDescending(f => f.Position ?? int.MaxValue))
            {
                if (TryApplySensitiveFix(ref text, fix))
                {
                    applied += 1;
                    totalApplied += 1;
                }
                else skipped += 1;
            }

            totalSkipped += skipped;
            var savedContent = text;

            if (applied > 0)
            {
                contentEntity.Content = text;
                contentEntity.TokenCount = text.Length / 2;
                contentEntity.UpdatedAt = DateTime.UtcNow;
                await _store.UpsertContentAsync(contentEntity);

                var persisted = await _store.GetContentAsync(novelId, group.Key);
                savedContent = persisted?.Content ?? text;
            }

            var remaining = _sensitiveWordChecker.Scan(savedContent).Count;
            totalRemaining += remaining;
            applyResults.Add(new ChapterSensitiveWordApplyResult(
                group.Key, applied, skipped, remaining, applied > 0 ? savedContent : null));
        }

        return new ApplySensitiveWordFixesResult(applyResults, totalApplied, totalSkipped, totalRemaining);
    }

    private static IReadOnlyList<SensitiveWordHitItem> MergeSensitiveHits(
        IReadOnlyList<SensitiveWordHitItem> primary,
        IReadOnlyList<SensitiveWordHitItem> supplement)
    {
        var merged = new List<SensitiveWordHitItem>(primary);
        var occupied = primary
            .Select(h => (h.Position, End: h.Position + h.Word.Length))
            .ToList();

        foreach (var hit in supplement)
        {
            var end = hit.Position + hit.Word.Length;
            if (occupied.Any(o => hit.Position < o.End && end > o.Position))
                continue;
            merged.Add(hit);
            occupied.Add((hit.Position, end));
        }

        return merged.OrderBy(h => h.Position).ToList();
    }

    private async Task<IReadOnlyList<SensitiveWordHitItem>> EnrichSensitiveWordHitsAsync(
        string chapterContent,
        IReadOnlyList<SensitiveWordHitItem> hits,
        bool useAiReplacement,
        Func<string, Task>? onReplaceStream,
        CancellationToken ct)
    {
        if (hits.Count == 0)
            return hits;

        var presets = _sensitiveWordChecker.GetWordPresets();
        IReadOnlyDictionary<string, SensitiveWordReplacementSuggestion> aiReplacements =
            useAiReplacement
                ? await _ollama.SuggestSensitiveWordReplacementsAsync(chapterContent, hits, presets, ct, onReplaceStream)
                : new Dictionary<string, SensitiveWordReplacementSuggestion>();

        return hits.Select(hit =>
        {
            var lookupWord = hit.CanonicalWord ?? hit.Word;
            string? replacement = null;
            string? reason = null;

            if (aiReplacements.TryGetValue(lookupWord, out var ai))
            {
                replacement = ai.Replacement;
                reason = ai.Reason;
            }
            else if (aiReplacements.TryGetValue(hit.Word, out var aiByMatched))
            {
                replacement = aiByMatched.Replacement;
                reason = aiByMatched.Reason;
            }
            else if (presets.TryGetValue(lookupWord, out var preset))
            {
                replacement = preset;
                reason = "词库预设";
            }
            else
            {
                replacement = _sensitiveWordChecker.GetCategoryDefaultReplacement(hit.CategoryId) ?? "某位人物";
                reason = hit.ReplacementReason ?? "分类默认";
            }

            return hit with { Replacement = replacement, ReplacementReason = reason };
        }).ToList();
    }

    private static bool TryApplySensitiveFix(ref string content, SensitiveWordFixDecision fix)
    {
        if (string.IsNullOrWhiteSpace(fix.Word) || string.IsNullOrWhiteSpace(fix.Replacement))
            return false;

        if (fix.Position is int pos && pos >= 0 && pos + fix.Word.Length <= content.Length)
        {
            if (content.AsSpan(pos, fix.Word.Length).SequenceEqual(fix.Word.AsSpan()))
            {
                content = string.Concat(content.AsSpan(0, pos), fix.Replacement, content.AsSpan(pos + fix.Word.Length));
                return true;
            }
        }

        if (!string.IsNullOrWhiteSpace(fix.ContextSnippet)
            && content.Contains(fix.ContextSnippet, StringComparison.Ordinal))
        {
            var ctxIndex = content.IndexOf(fix.ContextSnippet, StringComparison.Ordinal);
            var searchEnd = Math.Min(content.Length, ctxIndex + fix.ContextSnippet.Length + fix.Word.Length * 3);
            var localIndex = content.IndexOf(fix.Word, ctxIndex, searchEnd - ctxIndex, StringComparison.Ordinal);
            if (localIndex >= 0)
            {
                content = string.Concat(content.AsSpan(0, localIndex), fix.Replacement, content.AsSpan(localIndex + fix.Word.Length));
                return true;
            }
        }

        var index = content.IndexOf(fix.Word, StringComparison.Ordinal);
        if (index < 0) return false;

        content = string.Concat(content.AsSpan(0, index), fix.Replacement, content.AsSpan(index + fix.Word.Length));
        return true;
    }

    public async IAsyncEnumerable<string> StreamCreativeFrameworkAsync(
        Guid userId, Guid novelId, CreativeFrameworkRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct,
        Guid? jobId = null)
    {
        if (jobId.HasValue)
        {
            await _jobService.MarkRunningAsync(userId, jobId.Value, ct);
        }

        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        var analysisMarkdown = await GetOptionalReferenceAnalysisAsync(novel, storageDir, ct) ?? string.Empty;

        var clampedCount = Math.Clamp(request.ChapterCount, 1, _options.MaxChapterCount);
        var wordCount = Math.Max(request.WordCountPerChapter, 500);

        var sb = new StringBuilder();
        await foreach (var chunk in _ollama.StreamCreativeFrameworkRawAsync(
            analysisMarkdown,
            BuildCreativeUserDescription(novel, HasReferenceContext(analysisMarkdown)),
            request.CreativeBrief,
            clampedCount,
            wordCount,
            novel.AudienceGender,
            ct))
        {
            sb.Append(chunk);
            if (jobId.HasValue) await _jobService.AppendStreamTextAsync(userId, jobId.Value, chunk, ct);
            yield return chunk;
        }

        var framework = _ollama.ParseCreativeFrameworkResponse(sb.ToString(), clampedCount);
        await PersistCreativeFrameworkAsync(userId, novel, novelId, framework, storageDir, clampedCount, wordCount, ct);

        if (jobId.HasValue) await _jobService.MarkCompletedAsync(userId, jobId.Value, ct);
    }

    public async IAsyncEnumerable<string> StreamGenerateCharactersAsync(
        Guid userId, Guid novelId,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct,
        Guid? jobId = null)
    {
        if (jobId.HasValue) await _jobService.MarkRunningAsync(userId, jobId.Value, ct);

        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var outlineMarkdown = await ReadFileSafeAsync(novel.OutlineFilePath, ct);
        var skillMarkdown = await ReadFileSafeAsync(novel.SkillFilePath, ct);
        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        var existingCharacters = await _store.GetCharactersAsync(novelId);
        var frameworkCharacters = await ReadFileSafeAsync(Path.Combine(storageDir, "character_setting.md"), ct);
        if (existingCharacters.Count == 0 && frameworkCharacters != "(无内容)")
        {
            outlineMarkdown = outlineMarkdown + "\n\n## 已有角色设定\n" + frameworkCharacters;
        }

        var sb = new StringBuilder();
        await foreach (var chunk in _ollama.StreamGenerateCharactersRawAsync(outlineMarkdown, skillMarkdown, ct))
        {
            sb.Append(chunk);
            if (jobId.HasValue) await _jobService.AppendStreamTextAsync(userId, jobId.Value, chunk, ct);
            yield return chunk;
        }

        var characters = await ResolveGeneratedCharactersAsync(
            sb.ToString(), outlineMarkdown, skillMarkdown, frameworkCharacters, ct);
        if (characters.Count == 0)
        {
            throw new InvalidOperationException("模型未返回可识别的角色列表，请重新生成创作框架或稍后重试。");
        }

        await _store.ClearRelationsAsync(novelId);
        await _store.ClearCharactersAsync(novelId);

        var entities = characters.Select(c =>
        {
            var normalized = NovelCharacterNormalizer.Normalize(c);
            return new NovelCharacterEntity
            {
                Id = Guid.NewGuid(),
                NovelId = novelId,
                Name = normalized.Name,
                Alias = normalized.Alias,
                Role = normalized.Role,
                Description = normalized.Description,
                Personality = normalized.Personality,
                Backstory = normalized.Backstory,
                Appearance = normalized.Appearance,
                Goal = normalized.Goal,
                SortOrder = normalized.SortOrder,
                CreatedAt = DateTime.UtcNow
            };
        }).ToList();

        await _store.AddCharactersAsync(entities);
        await SyncCharacterSettingFileAsync(novelId, entities, ct);
        await PersistCharacterRelationsAsync(novelId, characters, entities, outlineMarkdown, ct);

        novel.Status = Math.Max(novel.Status, 2);
        novel.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(novel);

        if (jobId.HasValue) await _jobService.MarkCompletedAsync(userId, jobId.Value, ct);
    }

    public async IAsyncEnumerable<string> StreamCheckChapterConsistencyAsync(
        Guid userId, Guid novelId, Guid chapterId,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct,
        Guid? jobId = null)
    {
        if (jobId.HasValue) await _jobService.MarkRunningAsync(userId, jobId.Value, ct);

        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        var content = await _store.GetContentAsync(novelId, chapterId)
            ?? throw new InvalidOperationException("章节正文不存在。");

        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        var outline = await ReadFileSafeAsync(novel.OutlineFilePath, ct);

        var sb = new StringBuilder();
        if (novel.FictionFormat == 1)
        {
            var maxWords = novel.MaxWordCount > 0 ? novel.MaxWordCount : 10000;
            var prompt = ShortStorySkillDefaults.BuildQualityReviewPrompt(
                outline, content.Content ?? string.Empty, maxWords);
            await foreach (var chunk in _ollama.StreamTextAsync(prompt, ct))
            {
                sb.Append(chunk);
                if (jobId.HasValue) await _jobService.AppendStreamTextAsync(userId, jobId.Value, chunk, ct);
                yield return chunk;
            }
        }
        else
        {
            var world = await ReadFileSafeAsync(Path.Combine(storageDir, "worldbuilding.md"), ct);
            var characters = await ReadFileSafeAsync(Path.Combine(storageDir, "character_setting.md"), ct);
            var previous = await BuildPreviousChaptersAsync(novelId, chapterId, 1200, ct);

            await foreach (var chunk in _ollama.StreamTextAsync(
                BuildConsistencyCheckPrompt(outline, world, characters, previous, content.Content ?? string.Empty), ct))
            {
                sb.Append(chunk);
                if (jobId.HasValue) await _jobService.AppendStreamTextAsync(userId, jobId.Value, chunk, ct);
                yield return chunk;
            }
        }

        var report = sb.ToString();
        Directory.CreateDirectory(storageDir);
        await File.WriteAllTextAsync(Path.Combine(storageDir, $"consistency_{chapterId}.md"), report, ct);
    }

    public async IAsyncEnumerable<string> StreamPolishChapterAsync(
        Guid userId, Guid novelId, Guid chapterId, PolishChapterRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct,
        Guid? jobId = null)
    {
        if (jobId.HasValue) await _jobService.MarkRunningAsync(userId, jobId.Value, ct);

        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        if (novel.FictionFormat == 1)
        {
            chapterId = await EnsureSingleShortStoryChapterAsync(userId, novel, ct);
        }

        var content = await _store.GetContentAsync(novelId, chapterId)
            ?? throw new InvalidOperationException("章节正文不存在。");
        var chapters = await _store.GetChaptersAsync(novelId);
        var chapter = chapters.FirstOrDefault(c => c.Id == chapterId)
            ?? throw new InvalidOperationException("章节不存在。");

        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        var reportPath = Path.Combine(storageDir, $"consistency_{chapterId}.md");
        var report = File.Exists(reportPath)
            ? await File.ReadAllTextAsync(reportPath, ct)
            : string.Empty;
        if (novel.FictionFormat != 1)
        {
            if (IsFallbackConsistencyReport(report))
            {
                report = (await CheckChapterConsistencyAsync(userId, novelId, chapterId, ct)).ReportMarkdown;
            }
            else if (string.IsNullOrWhiteSpace(report))
            {
                report = (await CheckChapterConsistencyAsync(userId, novelId, chapterId, ct)).ReportMarkdown;
            }
        }

        var skill = await ReadFileSafeAsync(novel.SkillFilePath, ct);

        var sb = new StringBuilder();
        if (novel.FictionFormat == 1)
        {
            var maxWords = novel.MaxWordCount > 0 ? novel.MaxWordCount : 10000;
            var referenceWords = FanqieContentFormatter.CountWords(content.Content ?? string.Empty);
            var prompt = ShortStorySkillDefaults.BuildPolishPrompt(
                content.Content ?? string.Empty,
                skill,
                maxWords,
                referenceWords,
                request.PolishInstruction);
            await foreach (var chunk in _ollama.StreamTextAsync(prompt, ct))
            {
                sb.Append(chunk);
                if (jobId.HasValue) await _jobService.AppendStreamTextAsync(userId, jobId.Value, chunk, ct);
                yield return chunk;
            }

            var polished = TruncateToMaxWords(_ollama.CleanGeneratedContent(sb.ToString()), maxWords);
            content.Content = polished;
            content.TokenCount = FanqieContentFormatter.CountWords(polished);
        }
        else
        {
            var minWordCount = Math.Max(request.MinWordCount ?? chapter.WordCountTarget, chapter.WordCountTarget);
            await foreach (var chunk in _ollama.StreamTextAsync(
                BuildPolishChapterPrompt(content.Content ?? string.Empty, skill, report, minWordCount, request.PolishInstruction), ct))
            {
                sb.Append(chunk);
                if (jobId.HasValue) await _jobService.AppendStreamTextAsync(userId, jobId.Value, chunk, ct);
                yield return chunk;
            }

            var polished = _ollama.CleanGeneratedContent(sb.ToString());
            content.Content = polished;
            content.TokenCount = polished.Length / 2;
        }

        content.AiModel = _options.AnalysisModel;
        content.UpdatedAt = DateTime.UtcNow;
        await _store.UpsertContentAsync(content);
        await _store.UpdateChapterStatusAsync(userId, chapterId, 2);

        if (novel.FictionFormat != 1)
        {
            ScheduleCharacterSyncFromChapter(userId, novelId, chapterId, "streaming polish");
        }

        if (jobId.HasValue) await _jobService.MarkCompletedAsync(userId, jobId.Value, ct);
    }

    public async Task<IReadOnlyList<NovelCharacterItem>> GenerateCharactersAsync(
        Guid userId, Guid novelId, CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var outlineMarkdown = await ReadFileSafeAsync(novel.OutlineFilePath, ct);
        var skillMarkdown = await ReadFileSafeAsync(novel.SkillFilePath, ct);
        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        var existingCharacters = await _store.GetCharactersAsync(novelId);
        var frameworkCharacters = await ReadFileSafeAsync(Path.Combine(storageDir, "character_setting.md"), ct);
        if (existingCharacters.Count == 0 && frameworkCharacters != "(无内容)")
        {
            outlineMarkdown = outlineMarkdown + "\n\n## 已有角色设定\n" + frameworkCharacters;
        }

        var characters = await ResolveGeneratedCharactersAsync(
            string.Empty, outlineMarkdown, skillMarkdown, frameworkCharacters, ct);
        if (characters.Count == 0)
        {
            throw new InvalidOperationException("模型未返回可识别的角色列表，请重新生成创作框架或稍后重试。");
        }

        await _store.ClearRelationsAsync(novelId);
        await _store.ClearCharactersAsync(novelId);

        var entities = characters.Select(c =>
        {
            var normalized = NovelCharacterNormalizer.Normalize(c);
            return new NovelCharacterEntity
            {
                Id = Guid.NewGuid(),
                NovelId = novelId,
                Name = normalized.Name,
                Alias = normalized.Alias,
                Role = normalized.Role,
                Description = normalized.Description,
                Personality = normalized.Personality,
                Backstory = normalized.Backstory,
                Appearance = normalized.Appearance,
                Goal = normalized.Goal,
                SortOrder = normalized.SortOrder,
                CreatedAt = DateTime.UtcNow
            };
        }).ToList();

        await _store.AddCharactersAsync(entities);
        await SyncCharacterSettingFileAsync(novelId, entities, ct);
        await PersistCharacterRelationsAsync(novelId, characters, entities, outlineMarkdown, ct);

        if (novel.Status < 3)
        {
            await _store.UpdateStatusAsync(userId, novelId, 2);
        }

        return entities.Select(MapCharacterItem).ToList();
    }

    public async Task<IReadOnlyList<NovelCharacterItem>> GetCharactersAsync(Guid userId, Guid novelId)
    {
        _ = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var characters = await _store.GetCharactersAsync(novelId);
        return characters.Select(MapCharacterItem).ToList();
    }

    public async Task<IReadOnlyList<NovelCharacterItem>> SaveCharactersAsync(
        Guid userId, Guid novelId, SaveCharactersRequest request)
    {
        _ = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var existing = await _store.GetCharactersAsync(novelId);
        var existingIds = existing.Select(c => c.Id).ToHashSet();
        var incomingIds = request.Characters
            .Where(c => c.Id.HasValue && c.Id.Value != Guid.Empty)
            .Select(c => c.Id!.Value)
            .ToHashSet();

        foreach (var removedId in existingIds.Except(incomingIds))
        {
            await _store.DeleteRelationsForCharacterAsync(novelId, removedId);
            await _store.DeleteCharacterAsync(novelId, removedId);
        }

        var saved = new List<NovelCharacterEntity>();
        foreach (var item in request.Characters)
        {
            if (string.IsNullOrWhiteSpace(item.Name))
            {
                continue;
            }

            if (item.Id.HasValue && item.Id.Value != Guid.Empty && existingIds.Contains(item.Id.Value))
            {
                var entity = existing.First(c => c.Id == item.Id.Value);
                entity.Name = NovelCharacterNormalizer.SafeName(item.Name, item.SortOrder);
                entity.Alias = item.Alias;
                entity.Role = item.Role;
                entity.Description = item.Description;
                entity.Personality = item.Personality;
                entity.Backstory = item.Backstory;
                entity.Appearance = item.Appearance;
                entity.Goal = item.Goal;
                entity.SpeakingStyle = item.SpeakingStyle;
                entity.HabitualActions = item.HabitualActions;
                entity.Relationships = item.Relationships;
                entity.PlotState = item.PlotState;
                entity.SortOrder = item.SortOrder;
                await _store.UpdateCharacterAsync(entity);
                saved.Add(entity);
                continue;
            }

            var created = new NovelCharacterEntity
            {
                Id = Guid.NewGuid(),
                NovelId = novelId,
                Name = NovelCharacterNormalizer.SafeName(item.Name, item.SortOrder),
                Alias = item.Alias,
                Role = item.Role,
                Description = item.Description,
                Personality = item.Personality,
                Backstory = item.Backstory,
                Appearance = item.Appearance,
                Goal = item.Goal,
                SpeakingStyle = item.SpeakingStyle,
                HabitualActions = item.HabitualActions,
                Relationships = item.Relationships,
                PlotState = item.PlotState,
                SortOrder = item.SortOrder,
                CreatedAt = DateTime.UtcNow
            };
            await _store.AddCharactersAsync([created]);
            saved.Add(created);
        }

        return saved.Select(MapCharacterItem).ToList();
    }

    public async Task<SyncCharactersFromChapterResult> SyncCharactersFromChapterAsync(
        Guid userId, Guid novelId, Guid chapterId, CancellationToken ct)
    {
        _ = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var content = await _store.GetContentAsync(novelId, chapterId)
            ?? throw new InvalidOperationException("章节正文不存在，无法同步人物。");

        var chapters = await _store.GetChaptersAsync(novelId);
        var chapter = chapters.FirstOrDefault(c => c.Id == chapterId)
            ?? throw new InvalidOperationException("章节不存在。");

        if (string.IsNullOrWhiteSpace(content.Content))
        {
            throw new InvalidOperationException("章节正文为空，无法同步人物。");
        }

        var existingEntities = await _store.GetCharactersAsync(novelId);
        var existingProfiles = existingEntities.Select(EntityToProfile).ToList();
        var existingSummary = BuildCharacterProfilesSummary(existingProfiles);

        var analysis = await _ollama.AnalyzeChapterAsync(
            content.Content,
            chapter.ChapterNumber,
            existingSummary,
            ct);

        if (analysis.Characters.Count == 0)
        {
            return new SyncCharactersFromChapterResult(
                chapterId,
                0,
                0,
                existingEntities.Select(MapCharacterItem).ToList());
        }

        var mergedProfiles = await MergeCharacterProfilesAsync(
            existingProfiles, analysis.Characters, null, ct);
        var beforeNames = existingEntities
            .Select(e => e.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var incomingNames = analysis.Characters
            .Select(c => c.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var entities = await MergeCharacterProfilesIntoStoreAsync(
            novelId, existingEntities, mergedProfiles, ct);

        var addedCount = mergedProfiles.Count(p => !beforeNames.Contains(p.Name));
        var updatedCount = mergedProfiles.Count(p =>
            beforeNames.Contains(p.Name) && incomingNames.Contains(p.Name));

        return new SyncCharactersFromChapterResult(
            chapterId,
            addedCount,
            updatedCount,
            entities.Select(MapCharacterItem).ToList());
    }

    public async Task<ReconcileCharactersFromContentResult> ReconcileCharactersFromContentAsync(
        Guid userId, Guid novelId, ReconcileCharactersFromContentRequest request, CancellationToken ct)
    {
        _ = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var allChapters = (await _store.GetChaptersAsync(novelId))
            .Where(c => c.Status >= 1)
            .OrderBy(c => c.ChapterNumber)
            .ToList();

        if (request.ChapterIds is { Count: > 0 })
        {
            var selected = request.ChapterIds.ToHashSet();
            allChapters = allChapters.Where(c => selected.Contains(c.Id)).ToList();
        }

        if (allChapters.Count == 0)
        {
            throw new InvalidOperationException("暂无已生成正文的章节，无法更新人物库。");
        }

        const int maxChapters = 50;
        if (allChapters.Count > maxChapters)
        {
            allChapters = allChapters.TakeLast(maxChapters).ToList();
        }

        var existingEntities = await _store.GetCharactersAsync(novelId);
        var existingProfiles = existingEntities.Select(EntityToProfile).ToList();
        var mergedFromContent = new List<CharacterProfileOllamaResult>();
        var chapterEvidence = new List<(int ChapterNumber, string Summary, IReadOnlyList<string> CharacterNames)>();

        foreach (var chapter in allChapters)
        {
            ct.ThrowIfCancellationRequested();

            var content = await _store.GetContentAsync(novelId, chapter.Id);
            if (content is null || string.IsNullOrWhiteSpace(content.Content))
            {
                continue;
            }

            var summaryContext = BuildCharacterProfilesSummary(
                mergedFromContent.Count > 0 ? mergedFromContent : existingProfiles);
            var analysis = await _ollama.AnalyzeChapterAsync(
                content.Content,
                chapter.ChapterNumber,
                summaryContext,
                ct);

            if (analysis.Characters.Count > 0)
            {
                mergedFromContent = LocalMergeCharacterProfiles(mergedFromContent, analysis.Characters);
            }

            chapterEvidence.Add((
                chapter.ChapterNumber,
                analysis.Summary,
                analysis.Characters.Select(c => c.Name).ToList()));
        }

        if (mergedFromContent.Count == 0 && chapterEvidence.Count == 0)
        {
            throw new InvalidOperationException("未能从正文中提取人物信息，请稍后重试。");
        }

        var reconciledProfiles = (await _ollama.ReconcileCharactersFromContentAsync(
            existingProfiles,
            mergedFromContent,
            chapterEvidence,
            ct)).ToList();

        if (reconciledProfiles.Count == 0)
        {
            reconciledProfiles = LocalMergeCharacterProfiles(existingProfiles, mergedFromContent);
        }

        var previousNames = existingEntities
            .Select(e => e.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var reconciledNames = reconciledProfiles
            .Select(p => p.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var removedNames = previousNames
            .Except(reconciledNames, StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var addedNames = reconciledNames
            .Except(previousNames, StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var updatedCount = reconciledNames
            .Intersect(previousNames, StringComparer.OrdinalIgnoreCase)
            .Count();

        var entities = await ReplaceCharacterProfilesAsync(novelId, reconciledProfiles, ct);

        return new ReconcileCharactersFromContentResult(
            removedNames.Count,
            addedNames.Count,
            updatedCount,
            removedNames,
            addedNames,
            chapterEvidence.Count,
            entities.Select(MapCharacterItem).ToList());
    }

    public async Task<CharacterGraphData> GetCharacterGraphAsync(Guid userId, Guid novelId)
    {
        _ = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var characters = await _store.GetCharactersAsync(novelId);
        var relations = await _store.GetRelationsAsync(novelId);

        var maxImportance = characters.Count;
        var nodes = characters.Select((c, i) => new CharacterNode(
            c.Id, c.Name, c.Role,
            Math.Round(1.0 - (double)i / maxImportance, 2))).ToList();

        var edges = relations
            .Where(r => characters.Any(c => c.Id == r.CharacterAId)
                     && characters.Any(c => c.Id == r.CharacterBId))
            .Select(r => new CharacterEdge(
                r.CharacterAId, r.CharacterBId, r.RelationType, r.Strength))
            .ToList();

        return new CharacterGraphData(nodes, edges);
    }

    public async Task<IReadOnlyList<NovelChapterItem>> GenerateChaptersAsync(
        Guid userId, Guid novelId, int chapterCount, int wordCountPerChapter, CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var outlineMarkdown = await ReadFileSafeAsync(novel.OutlineFilePath, ct);
        var skillMarkdown = await ReadFileSafeAsync(novel.SkillFilePath, ct);

        var clampedCount = Math.Clamp(chapterCount, 1, _options.MaxChapterCount);
        var chapters = await _ollama.GenerateChaptersAsync(
            outlineMarkdown, skillMarkdown, clampedCount, wordCountPerChapter, ct);
        if (chapters.Count == 0)
        {
            throw new InvalidOperationException("模型未返回可识别的章节目录，请稍后重试或减少章节数量。");
        }

        var entities = chapters.Select(c => new NovelChapterEntity
        {
            Id = Guid.NewGuid(),
            NovelId = novelId,
            ChapterNumber = c.ChapterNumber,
            Title = c.Title,
            Description = c.Description,
            Status = 0,
            WordCountTarget = wordCountPerChapter,
            SortOrder = c.ChapterNumber,
            CreatedAt = DateTime.UtcNow
        }).ToList();

        await _store.AddChaptersAsync(entities);
        await _store.UpdateStatusAsync(userId, novelId, 3);

        return entities.Select(e => new NovelChapterItem(
            e.Id, e.ChapterNumber, e.Title, e.Description, e.Status, e.WordCountTarget)).ToList();
    }

    public async Task<IReadOnlyList<NovelVolumeItem>> GenerateVolumePlanAsync(Guid userId, Guid novelId, GenerateVolumePlanRequest request, CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var outlineMarkdown = await ReadFileSafeAsync(novel.OutlineFilePath, ct);
        var skillMarkdown = await ReadFileSafeAsync(novel.SkillFilePath, ct);
        var total = Math.Clamp(request.TotalChapterCount, 1, _options.MaxChapterCount);
        var perVolume = Math.Clamp(request.ChaptersPerVolume, 1, total);
        var wordCount = Math.Max(request.WordCountPerChapter, 500);
        var volumes = await _ollama.GenerateVolumesAsync(outlineMarkdown, skillMarkdown, total, perVolume, wordCount, ct);

        var entities = volumes.Select(v => new NovelVolumeEntity
        {
            Id = Guid.NewGuid(),
            NovelId = novelId,
            VolumeNumber = v.VolumeNumber,
            Name = v.Name,
            Description = v.Description,
            MainPlot = v.MainPlot,
            EmotionalArc = v.EmotionalArc,
            ChapterStart = v.ChapterStart,
            ChapterEnd = v.ChapterEnd,
            Status = 0,
            CreatedAt = DateTime.UtcNow
        }).ToList();

        await _store.AddVolumesAsync(entities);
        novel.Status = Math.Max(novel.Status, 3);
        novel.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(novel);
        return entities.Select(ToVolumeItem).ToList();
    }

    public async Task<IReadOnlyList<NovelChapterItem>> GenerateVolumeChaptersAsync(Guid userId, Guid novelId, Guid volumeId, int wordCountPerChapter, CancellationToken ct)
    {
        var saved = new List<NovelChapterItem>();
        await foreach (var update in StreamGenerateVolumeChaptersAsync(userId, novelId, volumeId, wordCountPerChapter, ct))
        {
            if (update.SavedChapters is not null)
            {
                saved.AddRange(update.SavedChapters);
            }
        }

        if (saved.Count == 0)
        {
            throw new InvalidOperationException("模型未返回可识别的本卷章节目录，请稍后重试。");
        }

        var volume = (await _store.GetVolumesAsync(novelId)).First(v => v.Id == volumeId);
        var expectedCount = volume.ChapterEnd - volume.ChapterStart + 1;
        var existingChapters = await _store.GetChaptersAsync(novelId);
        var volumeChapterNumbers = Enumerable.Range(volume.ChapterStart, expectedCount).ToHashSet();
        return existingChapters
            .Where(c => volumeChapterNumbers.Contains(c.ChapterNumber))
            .OrderBy(c => c.ChapterNumber)
            .Select(e => new NovelChapterItem(e.Id, e.ChapterNumber, e.Title, e.Description, e.Status, e.WordCountTarget))
            .ToList();
    }

    public async IAsyncEnumerable<VolumeChapterStreamUpdate> StreamGenerateVolumeChaptersAsync(
        Guid userId, Guid novelId, Guid volumeId, int wordCountPerChapter,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct,
        Guid? jobId = null)
    {
        if (jobId.HasValue) await _jobService.MarkRunningAsync(userId, jobId.Value, ct);

        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        var volume = (await _store.GetVolumesAsync(novelId)).FirstOrDefault(v => v.Id == volumeId)
            ?? throw new InvalidOperationException("分卷不存在。");

        var outlineMarkdown = await ReadFileSafeAsync(novel.OutlineFilePath, ct);
        var skillMarkdown = await ReadFileSafeAsync(novel.SkillFilePath, ct);
        var volumeResult = new VolumeOllamaResult(volume.VolumeNumber, volume.Name, volume.Description ?? string.Empty,
            volume.MainPlot ?? string.Empty, volume.EmotionalArc ?? string.Empty, volume.ChapterStart, volume.ChapterEnd);

        var existingChapters = await _store.GetChaptersAsync(novelId);
        var volumeExisting = existingChapters
            .Where(c => c.ChapterNumber >= volume.ChapterStart && c.ChapterNumber <= volume.ChapterEnd)
            .OrderBy(c => c.ChapterNumber)
            .ToList();
        var existingNumbers = volumeExisting.Select(c => c.ChapterNumber).ToHashSet();
        var expectedCount = volume.ChapterEnd - volume.ChapterStart + 1;

        var missingNumbers = Enumerable.Range(volume.ChapterStart, expectedCount)
            .Where(n => !existingNumbers.Contains(n))
            .ToList();

        if (missingNumbers.Count == 0)
        {
            throw new InvalidOperationException(
                $"本卷第 {volume.ChapterStart}–{volume.ChapterEnd} 章目录已完整（共 {expectedCount} 章），请前往「逐章生成」续写正文。");
        }

        var wordCount = Math.Max(wordCountPerChapter, 500);
        var totalSaved = 0;

        List<int> GetPendingNumbers() => Enumerable.Range(volume.ChapterStart, expectedCount)
            .Where(n => !existingNumbers.Contains(n))
            .ToList();

        var initialPending = GetPendingNumbers();
        yield return new VolumeChapterStreamUpdate(
            null,
            null,
            $"开始补全本卷目录：缺失 {initialPending.Count} 章（第 {initialPending[0]}–{initialPending[^1]} 章）");

        while (GetPendingNumbers() is { Count: > 0 } pending)
        {
            var batchList = pending.Take(VolumeChapterBatchSize).ToList();
            var batchStart = batchList[0];
            var batchEnd = batchList[^1];
            var context = await BuildVolumeChapterPlanningContextAsync(
                novelId, volume, volumeExisting, existingNumbers, batchStart, ct);
            var savedInBatch = 0;

            for (var attempt = 1; attempt <= VolumeChapterBatchMaxRetries && savedInBatch == 0; attempt++)
            {
                if (attempt > 1)
                {
                    yield return new VolumeChapterStreamUpdate(
                        null,
                        null,
                        $"第 {batchStart}–{batchEnd} 章解析不完整，正在重试（{attempt}/{VolumeChapterBatchMaxRetries}）…");
                }
                else
                {
                    yield return new VolumeChapterStreamUpdate(
                        null,
                        null,
                        $"正在生成第 {batchStart}–{batchEnd} 章目录（本批 {batchList.Count} 章，严格承接前文）…");
                }

                var sb = new StringBuilder();
                await foreach (var chunk in _ollama.StreamGenerateVolumeChaptersRawAsync(
                                   outlineMarkdown, skillMarkdown, volumeResult, wordCount,
                                   batchStart, batchEnd, context, ct))
                {
                    sb.Append(chunk);
                    if (jobId.HasValue) await _jobService.AppendStreamTextAsync(userId, jobId.Value, chunk, ct);
                    yield return new VolumeChapterStreamUpdate(chunk, null, null);
                }

                var parsed = _ollama.ParseVolumeChaptersResponse(sb.ToString(), volumeResult, batchStart, batchEnd);
                var remapped = NovelChapterNormalizer.RemapToTargetNumbers(parsed, batchList);
                if (remapped.Count == 0)
                {
                    continue;
                }

                if (remapped.Count < batchList.Count)
                {
                    yield return new VolumeChapterStreamUpdate(
                        null,
                        null,
                        $"本批仅解析到 {remapped.Count}/{batchList.Count} 章，将重试（{attempt}/{VolumeChapterBatchMaxRetries}）…");
                    continue;
                }

                var entities = new List<NovelChapterEntity>();
                var updatedItems = new List<NovelChapterItem>();

                foreach (var c in remapped)
                {
                    if (!existingNumbers.Contains(c.ChapterNumber))
                    {
                        entities.Add(new NovelChapterEntity
                        {
                            Id = Guid.NewGuid(),
                            NovelId = novelId,
                            ChapterNumber = c.ChapterNumber,
                            Title = c.Title,
                            Description = c.Description,
                            Status = 0,
                            WordCountTarget = wordCount,
                            SortOrder = c.ChapterNumber,
                            CreatedAt = DateTime.UtcNow
                        });
                        continue;
                    }

                    var existing = volumeExisting.FirstOrDefault(e => e.ChapterNumber == c.ChapterNumber);
                    if (existing is null
                        || (!string.IsNullOrWhiteSpace(existing.Description)
                            && string.IsNullOrWhiteSpace(c.Description)))
                    {
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(existing.Description) && !string.IsNullOrWhiteSpace(c.Description))
                    {
                        existing.Title = c.Title;
                        existing.Description = c.Description;
                        await _store.UpdateChapterOutlineAsync(existing);
                        updatedItems.Add(new NovelChapterItem(
                            existing.Id, existing.ChapterNumber, existing.Title, existing.Description,
                            existing.Status, existing.WordCountTarget));
                    }
                }

                if (entities.Count == 0 && updatedItems.Count == 0)
                {
                    continue;
                }

                if (entities.Count > 0)
                {
                    await _store.AddChaptersAsync(entities);
                    foreach (var entity in entities)
                    {
                        existingNumbers.Add(entity.ChapterNumber);
                        volumeExisting.Add(entity);
                    }
                }

                savedInBatch = entities.Count + updatedItems.Count;
                totalSaved += savedInBatch;
                var savedItems = entities
                    .Select(e => new NovelChapterItem(e.Id, e.ChapterNumber, e.Title, e.Description, e.Status, e.WordCountTarget))
                    .Concat(updatedItems)
                    .OrderBy(e => e.ChapterNumber)
                    .ToList();

                yield return new VolumeChapterStreamUpdate(
                    null,
                    savedItems,
                    $"已保存第 {savedItems[0].ChapterNumber}–{savedItems[^1].ChapterNumber} 章（本批 {savedInBatch} 章，累计新增 {totalSaved} 章，仍缺 {GetPendingNumbers().Count} 章）");
            }

            if (savedInBatch == 0)
            {
                throw new InvalidOperationException(
                    $"第 {batchStart}–{batchEnd} 章目录生成失败，请检查写作模型配置后重试。已成功新增 {totalSaved} 章。");
            }
        }

        if (totalSaved == 0)
        {
            throw new InvalidOperationException("模型未返回可识别的本卷章节目录，请稍后重试。");
        }

        var plannedCount = existingNumbers.Count(n => n >= volume.ChapterStart && n <= volume.ChapterEnd);
        volume.Status = plannedCount >= expectedCount ? 1 : 0;
        await _store.UpdateVolumeAsync(volume);
        novel.Status = Math.Max(novel.Status, 3);
        novel.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(novel);

        if (jobId.HasValue) await _jobService.MarkCompletedAsync(userId, jobId.Value, ct);

        yield return new VolumeChapterStreamUpdate(
            null,
            null,
            $"本卷目录补全完成，本次新增 {totalSaved} 章，共 {existingNumbers.Count(n => n >= volume.ChapterStart && n <= volume.ChapterEnd)}/{expectedCount} 章。");
    }

    private async Task<string> BuildVolumeChapterPlanningContextAsync(
        Guid novelId,
        NovelVolumeEntity volume,
        List<NovelChapterEntity> volumeChapters,
        HashSet<int> existingNumbers,
        int nextChapterStart,
        CancellationToken ct)
    {
        var sb = new StringBuilder();
        sb.AppendLine("## 本卷规划（章节目录必须服务于此，禁止偏离）");
        sb.AppendLine($"卷名：{volume.Name}");
        if (!string.IsNullOrWhiteSpace(volume.Description))
        {
            sb.AppendLine($"卷简介：{volume.Description}");
        }
        if (!string.IsNullOrWhiteSpace(volume.MainPlot))
        {
            sb.AppendLine($"卷主线：{volume.MainPlot}");
        }
        if (!string.IsNullOrWhiteSpace(volume.EmotionalArc))
        {
            sb.AppendLine($"卷情绪线：{volume.EmotionalArc}");
        }
        sb.AppendLine($"本卷章节范围：第 {volume.ChapterStart}–{volume.ChapterEnd} 章");
        sb.AppendLine($"下一批必须从第 {nextChapterStart} 章连续续写，不得跳号、不得重开新故事线。");

        var priorOutlines = volumeChapters
            .Where(c => c.ChapterNumber < nextChapterStart)
            .OrderBy(c => c.ChapterNumber)
            .TakeLast(12)
            .Select(c => $"第{c.ChapterNumber}章 {c.Title}：{c.Description}");
        if (priorOutlines.Any())
        {
            sb.AppendLine();
            sb.AppendLine("## 本卷已有章节目录（必须承接）");
            foreach (var line in priorOutlines)
            {
                sb.AppendLine(line);
            }
        }

        var contents = await _store.GetAllContentsAsync(novelId);
        var written = volumeChapters
            .Where(c => c.ChapterNumber < nextChapterStart && c.Status >= 1)
            .OrderBy(c => c.ChapterNumber)
            .TakeLast(3)
            .ToList();
        if (written.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("## 已写正文摘要（目录须与此一致）");
            foreach (var chapter in written)
            {
                var content = contents.FirstOrDefault(c => c.ChapterId == chapter.Id)?.Content;
                if (string.IsNullOrWhiteSpace(content)) continue;
                var excerpt = content.Length > 600 ? content[^600..] : content;
                sb.AppendLine($"第{chapter.ChapterNumber}章《{chapter.Title}》结尾片段：…{excerpt}");
            }
        }

        var lastNumber = existingNumbers.Where(n => n >= volume.ChapterStart && n < nextChapterStart).DefaultIfEmpty(volume.ChapterStart - 1).Max();
        if (lastNumber >= volume.ChapterStart)
        {
            sb.AppendLine();
            sb.AppendLine($"## 衔接要求");
            sb.AppendLine($"第 {nextChapterStart} 章必须直接延续第 {lastNumber} 章结尾的人物状态、未解冲突与伏笔，推进本卷主线，不得写与本卷无关的支线开篇。");
        }

        return sb.ToString();
    }

    public async Task<bool> DeleteChapterAsync(Guid userId, Guid novelId, Guid chapterId)
    {
        _ = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        var chapters = await _store.GetChaptersAsync(novelId);
        var chapter = chapters.FirstOrDefault(c => c.Id == chapterId)
            ?? throw new InvalidOperationException("章节不存在。");

        var deleted = await _store.DeleteChapterAsync(novelId, chapterId);
        if (!deleted)
        {
            return false;
        }

        var volume = (await _store.GetVolumesAsync(novelId))
            .FirstOrDefault(v => chapter.ChapterNumber >= v.ChapterStart && chapter.ChapterNumber <= v.ChapterEnd);
        if (volume is not null)
        {
            var remaining = chapters
                .Where(c => c.Id != chapterId
                            && c.ChapterNumber >= volume.ChapterStart
                            && c.ChapterNumber <= volume.ChapterEnd)
                .Count();
            var expectedCount = volume.ChapterEnd - volume.ChapterStart + 1;
            volume.Status = remaining >= expectedCount ? 1 : 0;
            await _store.UpdateVolumeAsync(volume);
        }

        return true;
    }

    public async Task<IReadOnlyList<NovelChapterItem>> RenormalizeVolumeChaptersAsync(
        Guid userId, Guid novelId, Guid volumeId)
    {
        _ = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        var volume = (await _store.GetVolumesAsync(novelId)).FirstOrDefault(v => v.Id == volumeId)
            ?? throw new InvalidOperationException("分卷不存在。");

        var chapters = (await _store.GetChaptersAsync(novelId))
            .Where(c => c.ChapterNumber >= volume.ChapterStart && c.ChapterNumber <= volume.ChapterEnd)
            .OrderBy(c => c.ChapterNumber)
            .ToList();

        foreach (var chapter in chapters)
        {
            await _store.UpdateChapterOutlineAsync(chapter);
        }

        return chapters
            .Select(e => new NovelChapterItem(e.Id, e.ChapterNumber, e.Title, e.Description, e.Status, e.WordCountTarget))
            .ToList();
    }

    public async Task<IReadOnlyList<NovelVolumeItem>> GetVolumesAsync(Guid userId, Guid novelId)
    {
        _ = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        var volumes = await _store.GetVolumesAsync(novelId);
        return volumes.Select(ToVolumeItem).ToList();
    }

    public async Task<string> GenerateVolumeSkillAsync(Guid userId, Guid novelId, Guid volumeId, CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        var volume = (await _store.GetVolumesAsync(novelId)).FirstOrDefault(v => v.Id == volumeId)
            ?? throw new InvalidOperationException("分卷不存在。");

        var chapters = (await _store.GetChaptersAsync(novelId))
            .Where(c => c.ChapterNumber >= volume.ChapterStart && c.ChapterNumber <= volume.ChapterEnd)
            .OrderBy(c => c.ChapterNumber)
            .ToList();
        var contents = await _store.GetAllContentsAsync(novelId);
        var sb = new StringBuilder();
        foreach (var chapter in chapters)
        {
            var content = contents.FirstOrDefault(c => c.ChapterId == chapter.Id)?.Content;
            if (string.IsNullOrWhiteSpace(content)) continue;
            sb.AppendLine($"## 第{chapter.ChapterNumber}章 {chapter.Title}");
            sb.AppendLine(content.Length > 1500 ? content[..1500] + "..." : content);
        }

        var outline = await ReadFileSafeAsync(novel.OutlineFilePath, ct);
        var volumeResult = new VolumeOllamaResult(volume.VolumeNumber, volume.Name, volume.Description ?? string.Empty,
            volume.MainPlot ?? string.Empty, volume.EmotionalArc ?? string.Empty, volume.ChapterStart, volume.ChapterEnd);
        var skill = await _ollama.GenerateVolumeSkillAsync(outline, volumeResult, sb.ToString(), ct);
        volume.VolumeSkill = skill;
        volume.Status = 2;
        await _store.UpdateVolumeAsync(volume);
        return skill;
    }

    public async Task<IReadOnlyList<NovelChapterItem>> GetChaptersAsync(Guid userId, Guid novelId)
    {
        var chapters = await _store.GetChaptersAsync(novelId);
        return chapters.Select(e => new NovelChapterItem(
            e.Id, e.ChapterNumber, e.Title, e.Description, e.Status, e.WordCountTarget)).ToList();
    }

    public async IAsyncEnumerable<string> StreamChapterContentAsync(
        Guid userId, Guid novelId, Guid chapterId,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct,
        Guid? jobId = null)
    {
        if (jobId.HasValue)
        {
            await _jobService.MarkRunningAsync(userId, jobId.Value, ct);
            await _jobService.UpdateProgressAsync(userId, jobId.Value, 5, "preparing", "准备章节生成上下文...", ct);
        }

        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var chapters = await _store.GetChaptersAsync(novelId);
        var chapter = chapters.FirstOrDefault(c => c.Id == chapterId)
            ?? throw new InvalidOperationException("章节不存在。");

        if (novel.FictionFormat == 1)
        {
            await foreach (var chunk in StreamShortStoryChapterContentCoreAsync(
                userId, novel, chapter, jobId, ct))
            {
                yield return chunk;
            }
            yield break;
        }

        var outlineMarkdown = await ReadFileSafeAsync(novel.OutlineFilePath, ct);
        var skillMarkdown = await ReadFileSafeAsync(novel.SkillFilePath, ct);
        await EnsureBookProseConstraintsInSkillAsync(novel, ct);
        skillMarkdown = await ReadFileSafeAsync(novel.SkillFilePath, ct);

        var chapterSkillPath = GetChapterSkillPath(novelId, chapterId);
        string? chapterSkillMarkdown = null;
        if (File.Exists(chapterSkillPath))
        {
            chapterSkillMarkdown = await File.ReadAllTextAsync(chapterSkillPath, ct);
        }
        else
        {
            chapterSkillMarkdown = BuildDefaultChapterSkillTemplate(
                chapter.ChapterNumber,
                chapter.Title ?? $"第{chapter.ChapterNumber}章",
                chapter.Description ?? string.Empty);
            var skillDir = Path.GetDirectoryName(chapterSkillPath);
            if (!string.IsNullOrEmpty(skillDir))
            {
                Directory.CreateDirectory(skillDir);
                await File.WriteAllTextAsync(chapterSkillPath, chapterSkillMarkdown, ct);
            }
        }

        var characters = await _store.GetCharactersAsync(novelId);
        var characterSetting = await ReadFileSafeAsync(Path.Combine(_options.StorageRoot, novelId.ToString(), "character_setting.md"), ct);
        var charactersJson = JsonSerializer.Serialize(new
        {
            SavedCharacters = characters.Select(c => new
            {
                c.Name, c.Role, c.Description, c.Personality, c.Appearance, c.Goal,
                c.SpeakingStyle, c.HabitualActions, c.Relationships, c.PlotState
            }),
            FrameworkCharacterSetting = characterSetting == "(无内容)" ? null : characterSetting,
            CharacterMdFiles = characters.Where(c => c.MdFilePath is not null && File.Exists(c.MdFilePath))
                .Select(c => new { c.Name, Path = c.MdFilePath })
        });

        var continuityContext = await BuildContinuityContextAsync(novelId, chapterId, ct);
        if (novel.SourceReferenceId.HasValue)
        {
            var refSummaries = await BuildReferenceChapterSummariesAsync(novel.SourceReferenceId.Value, ct);
            if (!string.IsNullOrWhiteSpace(refSummaries))
            {
                continuityContext = "## 参考库章节概要\n" + refSummaries + "\n\n" + continuityContext;
            }
        }

        if (jobId.HasValue)
        {
            await _jobService.UpdateProgressAsync(userId, jobId.Value, 10, "generating", "开始流式生成章节正文...", ct);
        }

        var sb = new StringBuilder();
        await foreach (var chunk in _ollama.GenerateChapterContentAsync(
            chapter.ChapterNumber, chapter.Title ?? $"第{chapter.ChapterNumber}章",
            chapter.Description ?? "", outlineMarkdown, skillMarkdown, chapterSkillMarkdown,
            charactersJson, continuityContext, chapter.WordCountTarget, novel.AudienceGender, ct))
        {
            sb.Append(chunk);
            if (jobId.HasValue)
            {
                await _jobService.AppendStreamTextAsync(userId, jobId.Value, chunk, ct);
            }
            yield return chunk;
        }

        var generatedText = _ollama.CleanGeneratedContent(sb.ToString());

        // Save content
        var content = new NovelContentEntity
        {
            Id = Guid.NewGuid(),
            NovelId = novelId,
            ChapterId = chapterId,
            Content = generatedText,
            TokenCount = generatedText.Length / 2, // rough estimate
            AiModel = _options.DefaultModel,
            CreatedAt = DateTime.UtcNow
        };
        await _store.UpsertContentAsync(content);
        await _store.UpdateChapterStatusAsync(userId, chapterId, 1);

        ScheduleCharacterSyncFromChapter(userId, novelId, chapterId, "generation");

        if (jobId.HasValue)
        {
            await _jobService.UpdateProgressAsync(userId, jobId.Value, 85, "consistency", "后台一致性检查...", ct);
        }

        await SaveConsistencyReportAfterGenerationAsync(
            novelId, chapterId, outlineMarkdown, generatedText, ct);

        if (jobId.HasValue)
        {
            await _jobService.MarkCompletedAsync(userId, jobId.Value, ct);
        }
    }

    private async IAsyncEnumerable<string> StreamShortStoryChapterContentCoreAsync(
        Guid userId,
        NovelEntity novel,
        NovelChapterEntity chapter,
        Guid? jobId,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        chapter = await EnsureSingleShortStoryChapterEntityAsync(userId, novel, chapter, ct);

        if (jobId.HasValue)
        {
            await _jobService.MarkRunningAsync(userId, jobId.Value, ct);
            await _jobService.UpdateProgressAsync(userId, jobId.Value, 5, "preparing", "准备短篇生成上下文...", ct);
        }

        var skillMarkdown = await ReadFileSafeAsync(novel.SkillFilePath, ct);
        await EnsureBookProseConstraintsInSkillAsync(novel, ct);
        skillMarkdown = await ReadFileSafeAsync(novel.SkillFilePath, ct);

        var audienceLabel = novel.AudienceGender switch
        {
            1 => "男频",
            2 => "女频",
            3 => "通用",
            _ => "未指定"
        };

        if (jobId.HasValue)
        {
            await _jobService.UpdateProgressAsync(userId, jobId.Value, 10, "generating", "开始流式生成短篇正文...", ct);
        }

        var maxWords = novel.MaxWordCount > 0 ? novel.MaxWordCount : 10000;
        var (minWords, _, _) = ShortStorySkillDefaults.ResolveWordBudget(maxWords);
        var writingModel = await _ollama.ResolveWritingModelAsync(ct);
        var modelLabel = $"{writingModel.ProviderName}/{writingModel.ModelName}";
        var maxTokens = ShortStorySkillDefaults.EstimateCompletionTokens(maxWords);
        var interactionHeader = await BuildShortStoryInteractionHeaderCoreAsync(
            novel, chapter, skillMarkdown, maxWords, modelLabel, maxTokens, ct);
        if (jobId.HasValue)
        {
            await _jobService.AppendStreamTextAsync(userId, jobId.Value, interactionHeader, ct);
        }

        var sb = new StringBuilder();
        await foreach (var chunk in _ollama.GenerateShortStoryContentAsync(
            novel.Title,
            novel.UserDescription ?? chapter.Description ?? string.Empty,
            novel.Genre,
            audienceLabel,
            novel.ContentTags,
            skillMarkdown,
            maxWords,
            ct))
        {
            sb.Append(chunk);
            if (jobId.HasValue)
            {
                await _jobService.AppendStreamTextAsync(userId, jobId.Value, chunk, ct);
            }
            yield return chunk;
        }

        var generatedText = TruncateToMaxWords(_ollama.CleanGeneratedContent(sb.ToString()), maxWords);
        var wordCount = FanqieContentFormatter.CountWords(generatedText);

        // 模型常把「上限」理解成写短，或被默认 max_tokens≈4k 截断：偏短时自动扩写/续写 1~3 轮
        for (var expandRound = 0; expandRound < 3 && wordCount < minWords; expandRound++)
        {
            var (expandPrompt, appendContinuation, expandMaxTokens) = _ollama.PrepareShortStoryExpand(
                generatedText,
                novel.Title,
                novel.UserDescription ?? chapter.Description ?? string.Empty,
                skillMarkdown,
                maxWords,
                wordCount);

            if (jobId.HasValue)
            {
                await _jobService.UpdateProgressAsync(
                    userId, jobId.Value, 55 + expandRound * 10, "expanding",
                    $"正文偏短（{wordCount}/{minWords}），正在{(appendContinuation ? "续写" : "扩写")}...", ct);
                var expandBanner = ShortStorySkillDefaults.BuildRequestParamsBanner(
                    maxWords, modelLabel, expandMaxTokens,
                    appendContinuation ? $"续写第 {expandRound + 1} 轮" : $"扩写第 {expandRound + 1} 轮",
                    wordCount);
                await _jobService.AppendStreamTextAsync(
                    userId, jobId.Value,
                    $"\n\n{expandBanner}【发送给模型的提示词】\n{expandPrompt}\n\n【模型输出】\n",
                    ct);
            }

            var expandSb = new StringBuilder();
            await foreach (var chunk in _ollama.StreamWritingPromptAsync(expandPrompt, expandMaxTokens, ct))
            {
                expandSb.Append(chunk);
                if (jobId.HasValue)
                {
                    await _jobService.AppendStreamTextAsync(userId, jobId.Value, chunk, ct);
                }
                yield return chunk;
            }

            var expandedPiece = TruncateToMaxWords(
                _ollama.CleanGeneratedContent(expandSb.ToString()), maxWords);
            if (string.IsNullOrWhiteSpace(expandedPiece))
                break;

            string candidate;
            if (appendContinuation)
            {
                candidate = TruncateToMaxWords(
                    (generatedText.TrimEnd() + "\n\n" + expandedPiece.TrimStart()).Trim(),
                    maxWords);
            }
            else
            {
                candidate = expandedPiece;
            }

            var expandedCount = FanqieContentFormatter.CountWords(candidate);
            if (expandedCount > wordCount)
            {
                generatedText = candidate;
                wordCount = expandedCount;
            }
            else
            {
                break;
            }
        }

        var content = new NovelContentEntity
        {
            Id = Guid.NewGuid(),
            NovelId = novel.Id,
            ChapterId = chapter.Id,
            Content = generatedText,
            TokenCount = FanqieContentFormatter.CountWords(generatedText),
            AiModel = modelLabel,
            CreatedAt = DateTime.UtcNow
        };
        await _store.UpsertContentAsync(content);
        await _store.UpdateChapterStatusAsync(userId, chapter.Id, 1);

        novel.Status = 4;
        novel.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(novel);

        if (jobId.HasValue)
        {
            await _jobService.UpdateProgressAsync(userId, jobId.Value, 85, "consistency", "后台一致性检查...", ct);
        }

        var outlineMarkdown = await ReadFileSafeAsync(novel.OutlineFilePath, ct);
        await SaveConsistencyReportAfterGenerationAsync(
            novel.Id, chapter.Id, outlineMarkdown, generatedText, ct);

        if (jobId.HasValue)
        {
            await _jobService.MarkCompletedAsync(userId, jobId.Value, ct);
        }
    }

    public async Task GenerateShortStoryContentHeadlessAsync(
        Guid userId, Guid novelId, Guid chapterId, Guid? jobId, CancellationToken ct)
    {
        var previousUserId = _hubUserContext.UserId;
        _hubUserContext.UserId = userId;
        try
        {
            var novel = await _store.FindByIdAsync(userId, novelId)
                ?? throw new InvalidOperationException("小说项目不存在。");
            if (novel.FictionFormat != 1)
                throw new InvalidOperationException("仅短篇小说支持后台生成。");

            var chapter = (await _store.GetChaptersAsync(novelId)).FirstOrDefault(c => c.Id == chapterId)
                ?? throw new InvalidOperationException("章节不存在。");

            await foreach (var _ in StreamShortStoryChapterContentCoreAsync(userId, novel, chapter, jobId, ct))
            {
                // consume stream; persistence handled in core
            }
        }
        finally
        {
            _hubUserContext.UserId = previousUserId;
        }
    }

    public async Task<string> BuildShortStoryInteractionHeaderAsync(
        Guid userId, Guid novelId, Guid chapterId, CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        if (novel.FictionFormat != 1)
            throw new InvalidOperationException("仅短篇小说支持该操作。");

        var chapter = (await _store.GetChaptersAsync(novelId)).FirstOrDefault(c => c.Id == chapterId)
            ?? throw new InvalidOperationException("章节不存在。");

        var skillMarkdown = await ReadFileSafeAsync(novel.SkillFilePath, ct);
        await EnsureBookProseConstraintsInSkillAsync(novel, ct);
        skillMarkdown = await ReadFileSafeAsync(novel.SkillFilePath, ct);
        var maxWords = novel.MaxWordCount > 0 ? novel.MaxWordCount : 10000;
        var writingModel = await _ollama.ResolveWritingModelAsync(ct);
        var modelLabel = $"{writingModel.ProviderName}/{writingModel.ModelName}";
        var maxTokens = ShortStorySkillDefaults.EstimateCompletionTokens(maxWords);
        return await BuildShortStoryInteractionHeaderCoreAsync(
            novel, chapter, skillMarkdown, maxWords, modelLabel, maxTokens, ct);
    }

    private Task<string> BuildShortStoryInteractionHeaderCoreAsync(
        NovelEntity novel,
        NovelChapterEntity chapter,
        string skillMarkdown,
        int maxWords,
        string modelLabel,
        int maxTokens,
        CancellationToken ct)
    {
        _ = ct;
        var audienceLabel = novel.AudienceGender switch
        {
            1 => "男频",
            2 => "女频",
            3 => "通用",
            _ => "未指定"
        };
        var prompt = _ollama.BuildShortStoryContentPrompt(
            novel.Title,
            novel.UserDescription ?? chapter.Description ?? string.Empty,
            novel.Genre,
            audienceLabel,
            novel.ContentTags,
            skillMarkdown,
            maxWords);
        var banner = ShortStorySkillDefaults.BuildRequestParamsBanner(
            maxWords, modelLabel, maxTokens, "正文生成");
        return Task.FromResult($"{banner}【发送给模型的提示词】\n{prompt}\n\n【模型输出】\n");
    }

    public async Task<ShortStoryQualityResult> ValidateShortStoryContentQualityAsync(
        Guid userId, Guid novelId, Guid chapterId, CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        var content = await _store.GetContentAsync(novelId, chapterId);
        var text = content?.Content ?? string.Empty;
        var wordCount = FanqieContentFormatter.CountWords(text);
        var maxWords = novel.MaxWordCount > 0 ? novel.MaxWordCount : 10000;
        var (minWords, _, _) = ShortStorySkillDefaults.ResolveWordBudget(maxWords);
        var issues = new List<string>();

        if (string.IsNullOrWhiteSpace(text)) issues.Add("正文为空");
        if (wordCount < minWords) issues.Add($"字数不足（{wordCount} < {minWords}，目标约 {maxWords}）");
        if (wordCount > maxWords) issues.Add($"字数超限（{wordCount} > {maxWords}）");
        if (HasExcessiveRepeatedLines(text)) issues.Add("存在大量重复段落");

        return new ShortStoryQualityResult(issues.Count == 0, wordCount, issues);
    }

    private static bool HasExcessiveRepeatedLines(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length < 4) return false;
        var counts = lines.GroupBy(l => l).ToDictionary(g => g.Key, g => g.Count());
        return counts.Any(kv => kv.Value >= 3 && kv.Key.Length > 20);
    }

    private static string TruncateToMaxWords(string text, int maxWords)
    {
        if (string.IsNullOrEmpty(text) || maxWords <= 0) return text;
        var count = 0;
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            sb.Append(ch);
            if (!char.IsWhiteSpace(ch))
            {
                count++;
                if (count >= maxWords) break;
            }
        }
        return sb.ToString().TrimEnd();
    }

    public async Task<NovelContentItem?> GetChapterContentAsync(
        Guid userId, Guid novelId, Guid chapterId)
    {
        var content = await _store.GetContentAsync(novelId, chapterId);
        if (content is null) return null;

        var chapters = await _store.GetChaptersAsync(novelId);
        var chapter = chapters.FirstOrDefault(c => c.Id == chapterId);

        return new NovelContentItem(
            chapterId,
            chapter?.ChapterNumber ?? 0,
            chapter?.Title,
            content.Content,
            content.TokenCount,
            content.AiModel);
    }

    public async IAsyncEnumerable<AnalysisProgress> StreamParseReferenceAsync(
        Guid userId, Guid novelId,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        yield return new AnalysisProgress("reading", "📖 正在读取参考小说文件...");

        var referenceText = await ReadFileSafeAsync(
            novel.ReferenceFileName is not null
                ? Path.Combine(_options.StorageRoot, novelId.ToString(), novel.ReferenceFileName)
                : null, ct);

        var userDescription = novel.UserDescription ?? "请根据参考小说风格，创作一篇同类型原创小说。";

        yield return new AnalysisProgress("analyzing", "🔍 正在分析小说风格与叙事结构...");

        // Do the actual parse
        var result = await _ollama.ParseReferenceAsync(referenceText, userDescription, ct);

        yield return new AnalysisProgress("analysis", "🧠 范本结构化解析文档已生成。\n\n" + result.AnalysisMarkdown);

        yield return new AnalysisProgress("outline", "📋 正在生成创作大纲...\n\n" + result.OutlineMarkdown);

        yield return new AnalysisProgress("skill", "✍️ 正在生成写作风格指南 (SKILL)...\n\n" + result.SkillMarkdown);

        // Save files
        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        Directory.CreateDirectory(storageDir);

        var outlinePath = Path.Combine(storageDir, "outline.md");
        await File.WriteAllTextAsync(outlinePath, result.OutlineMarkdown, ct);

        var skillPath = Path.Combine(storageDir, "writing_skill.md");
        await File.WriteAllTextAsync(skillPath, result.SkillMarkdown, ct);

        var analysisPath = Path.Combine(storageDir, "analysis.md");
        await File.WriteAllTextAsync(analysisPath, result.AnalysisMarkdown, ct);
        await _store.UpsertAnalysisAsync(new NovelAnalysisEntity
        {
            Id = Guid.NewGuid(),
            NovelId = novelId,
            BookOutline = result.OutlineMarkdown,
            StyleFeatures = result.StyleAnalysis,
            PlotPacing = result.StructureAnalysis,
            AnalysisMarkdown = result.AnalysisMarkdown,
            CreatedAt = DateTime.UtcNow
        });

        novel.OutlineFilePath = outlinePath;
        novel.SkillFilePath = skillPath;
        novel.Status = 1;
        novel.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(novel);

        yield return new AnalysisProgress("complete", "✅ 分析完成！");
    }

    public async Task<SkillDetail> GetSkillAsync(Guid userId, Guid novelId)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var content = await ReadFileSafeAsync(novel.SkillFilePath, CancellationToken.None);
        return new SkillDetail(novelId, content);
    }

    public async Task<SkillDetail> UpdateSkillAsync(Guid userId, Guid novelId, SkillUpdateRequest request)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        Directory.CreateDirectory(storageDir);
        var skillPath = Path.Combine(storageDir, "writing_skill.md");
        await File.WriteAllTextAsync(skillPath, request.Content);

        novel.SkillFilePath = skillPath;
        novel.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(novel);

        return new SkillDetail(novelId, request.Content);
    }

    public async Task<SkillDetail> CombineSkillsAsync(Guid userId, Guid novelId, SkillCombineRequest request)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        // Merge multiple skills into one via simple concatenation
        var combined = string.Join("\n\n---\n\n", request.SkillContents.Select((s, i) =>
            $"## SKILL {i + 1}\n\n{s}"));

        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        Directory.CreateDirectory(storageDir);
        var skillPath = Path.Combine(storageDir, "writing_skill.md");
        await File.WriteAllTextAsync(skillPath, combined);

        novel.SkillFilePath = skillPath;
        novel.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(novel);

        return new SkillDetail(novelId, combined);
    }

    public async Task<string> GetChapterSkillAsync(Guid userId, Guid novelId, Guid chapterId, CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        if (novel.FictionFormat == 1)
        {
            return string.IsNullOrWhiteSpace(novel.SkillFilePath) || !File.Exists(novel.SkillFilePath)
                ? "(无短篇 SKILL)"
                : await File.ReadAllTextAsync(novel.SkillFilePath, ct);
        }

        var skillPath = GetChapterSkillPath(novelId, chapterId);
        return File.Exists(skillPath) ? await File.ReadAllTextAsync(skillPath, ct) : "(无章节 SKILL)";
    }

    public async Task<string> GenerateChapterSkillAsync(Guid userId, Guid novelId, Guid chapterId, CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        if (novel.FictionFormat == 1)
        {
            chapterId = await EnsureSingleShortStoryChapterAsync(userId, novel, ct);
            return await RefreshShortStoryWritingSkillAsync(userId, novel, novelId, chapterId, ct);
        }

        var chapters = await _store.GetChaptersAsync(novelId);
        var contents = await _store.GetAllContentsAsync(novelId);
        var sortedChapters = chapters.OrderBy(c => c.ChapterNumber).ToList();

        var currentChapter = sortedChapters.FirstOrDefault(c => c.Id == chapterId)
            ?? throw new InvalidOperationException("章节不存在。");

        // Build previous chapters text
        var prevSb = new StringBuilder();
        foreach (var ch in sortedChapters.Where(c => c.ChapterNumber < currentChapter.ChapterNumber))
        {
            if (contents.FirstOrDefault(c => c.ChapterId == ch.Id)?.Content is { } content)
            {
                prevSb.AppendLine($"## 第{ch.ChapterNumber}章 {ch.Title}");
                prevSb.AppendLine(content.Length > 1000 ? content[..1000] + "..." : content);
                prevSb.AppendLine();
            }
        }

        var outlineMarkdown = await ReadFileSafeAsync(novel.OutlineFilePath, ct);
        var skillMarkdown = await ReadFileSafeAsync(novel.SkillFilePath, ct);

        var chapterSkill = await _ollama.GenerateChapterSkillAsync(
            outlineMarkdown, skillMarkdown,
            prevSb.ToString(),
            currentChapter.Description ?? currentChapter.Title ?? $"第{currentChapter.ChapterNumber}章",
            ct);

        // Save chapter skill
        var skillPath = GetChapterSkillPath(novelId, chapterId);
        var dir = Path.GetDirectoryName(skillPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        await File.WriteAllTextAsync(skillPath, chapterSkill, ct);

        return chapterSkill;
    }

    public async Task<string> UpdateChapterSkillAsync(Guid userId, Guid novelId, Guid chapterId, string content)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        if (novel.FictionFormat == 1)
        {
            if (string.IsNullOrWhiteSpace(novel.SkillFilePath))
            {
                throw new InvalidOperationException("短篇 SKILL 路径无效。");
            }

            var normalized = ShortStorySkillDefaults.EnsureConstraints(content);
            var shortStorySkillDir = Path.GetDirectoryName(novel.SkillFilePath);
            if (!string.IsNullOrEmpty(shortStorySkillDir)) Directory.CreateDirectory(shortStorySkillDir);
            await File.WriteAllTextAsync(novel.SkillFilePath, normalized);
            return normalized;
        }

        var skillPath = GetChapterSkillPath(novelId, chapterId);
        var dir = Path.GetDirectoryName(skillPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        await File.WriteAllTextAsync(skillPath, content);
        return content;
    }

    private static NovelCharacterItem MapCharacterItem(NovelCharacterEntity e) => new(
        e.Id, e.Name, e.Alias, e.Role, e.Description, e.Personality,
        e.Backstory, e.Appearance, e.Goal, e.SpeakingStyle, e.HabitualActions,
        e.Relationships, e.PlotState, e.MdFilePath, e.IsFromReference, e.SortOrder);

    private string GetChapterSkillPath(Guid novelId, Guid chapterId)
        => Path.Combine(GetNovelStorageDir(novelId), $"chapter_skill_{chapterId}.md");

    private async Task<string> RefreshShortStoryWritingSkillAsync(
        Guid userId,
        NovelEntity novel,
        Guid novelId,
        Guid chapterId,
        CancellationToken ct)
    {
        var outlineMarkdown = await ReadFileSafeAsync(novel.OutlineFilePath, ct);
        var skillMarkdown = await ReadFileSafeAsync(novel.SkillFilePath, ct);
        var content = await _store.GetContentAsync(novelId, chapterId);
        var audienceLabel = AudienceGenderLabel(novel.AudienceGender);

        var refreshed = await _ollama.RefreshShortStorySkillAsync(
            novel.Title,
            novel.UserDescription ?? string.Empty,
            outlineMarkdown,
            skillMarkdown,
            content?.Content,
            audienceLabel,
            ct);

        if (string.IsNullOrWhiteSpace(novel.SkillFilePath))
        {
            throw new InvalidOperationException("短篇 SKILL 路径无效。");
        }

        var dir = Path.GetDirectoryName(novel.SkillFilePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        await File.WriteAllTextAsync(novel.SkillFilePath, refreshed, ct);
        return refreshed;
    }

    private async Task<Guid> EnsureSingleShortStoryChapterAsync(
        Guid userId,
        NovelEntity novel,
        CancellationToken ct)
    {
        var chapter = await EnsureSingleShortStoryChapterEntityAsync(userId, novel, null, ct);
        return chapter.Id;
    }

    private async Task<NovelChapterEntity> EnsureSingleShortStoryChapterEntityAsync(
        Guid userId,
        NovelEntity novel,
        NovelChapterEntity? preferredChapter,
        CancellationToken ct)
    {
        if (novel.FictionFormat != 1)
        {
            return preferredChapter
                ?? throw new InvalidOperationException("仅短篇小说支持该操作。");
        }

        var chapters = (await _store.GetChaptersAsync(novel.Id))
            .OrderBy(c => c.ChapterNumber)
            .ThenBy(c => c.CreatedAt)
            .ToList();
        if (chapters.Count == 0)
        {
            throw new InvalidOperationException("短篇小说缺少正文条目。");
        }

        if (chapters.Count == 1)
        {
            return preferredChapter is not null && preferredChapter.Id == chapters[0].Id
                ? preferredChapter
                : chapters[0];
        }

        var contents = await _store.GetAllContentsAsync(novel.Id);
        NovelChapterEntity keep;
        if (preferredChapter is not null && chapters.Any(c => c.Id == preferredChapter.Id))
        {
            keep = chapters.First(c => c.Id == preferredChapter.Id);
        }
        else
        {
            keep = chapters
                .OrderByDescending(c =>
                    contents.FirstOrDefault(x => x.ChapterId == c.Id)?.Content is { Length: > 0 } text
                        ? FanqieContentFormatter.CountWords(text)
                        : 0)
                .ThenBy(c => c.ChapterNumber)
                .First();
        }

        foreach (var extra in chapters.Where(c => c.Id != keep.Id))
        {
            await DeleteChapterAsync(userId, novel.Id, extra.Id);
            _logger.LogWarning(
                "Removed extra short-story chapter {ChapterId} (No.{ChapterNumber}) for novel {NovelId}",
                extra.Id,
                extra.ChapterNumber,
                novel.Id);
        }

        return keep;
    }

    private async Task EnsureBookProseConstraintsInSkillAsync(NovelEntity novel, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(novel.SkillFilePath) || !File.Exists(novel.SkillFilePath))
        {
            return;
        }

        var content = await File.ReadAllTextAsync(novel.SkillFilePath, ct);
        if (novel.FictionFormat == 1)
        {
            var ensured = ShortStorySkillDefaults.EnsureConstraints(content);
            if (!string.Equals(ensured, content, StringComparison.Ordinal))
            {
                await File.WriteAllTextAsync(novel.SkillFilePath, ensured, ct);
            }

            return;
        }

        var missing = NovelProseConstraints.GetMissingSkillAppendix(content);
        if (missing is null)
        {
            return;
        }

        var updated = content.TrimEnd() + "\n\n" + missing;
        await File.WriteAllTextAsync(novel.SkillFilePath, updated, ct);
    }

    private static int NormalizeAudienceGender(int audienceGender)
        => audienceGender switch
        {
            1 => 1,
            2 => 2,
            _ => 3
        };

    private static string AudienceGenderLabel(int audienceGender)
        => audienceGender switch
        {
            1 => "男频",
            2 => "女频",
            _ => "通用"
        };

    private static string BuildDefaultChapterSkillTemplate(int chapterNumber, string chapterTitle, string chapterDescription)
        => $"""
           # 第 {chapterNumber} 章 · {chapterTitle} · 创作 SKILL

           ## 本章剧情要点
           {chapterDescription}

           ## 开篇钩子
           - 开篇须有强事件，同时 150 字内让读者感知场景与氛围（嵌在动作里的感官细节）。
           - 禁止纯景物慢热、回忆闪回、世界观说明书式开头。
           - 前 200~300 字内落地强钩子，让读者产生具体疑问。
           {(chapterNumber <= 1
               ? "- 第 1 章：300 字内抛出核心冲突，背景信息延后。"
               : "- 续章：禁止复述上章，从上一章末 3 秒内的感官延续切入，并点明空间位置。")}

           ## 场景锚定
           - 新场景切换先 2~4 句锚定地点与氛围，再接事件。
           - 每个主要场景段落开头至少 1 个环境细节；对话穿插声光气味与空间反馈。

           ## 节拍序列
           - 按「动作 → 反应 → 后果」推进，每 500~800 字至少一个戏剧节拍。
           - 每段只写一个节拍；章末用未完成动作或具体危机作钩子。

           ## 爽点设计
           - 本章至少 2 轮「压抑→释放」，写清具体事件与主角视角下的身体感受。
           - 释放须落在台词/动作/物件，禁止旁白宣布爽感。

           {NovelProseConstraints.BookSkillAppendix}
           """;

    public async Task<SkillDetail> GenerateSkillFromKeywordsAsync(Guid userId, Guid novelId, string keywords, CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var skillContent = await _ollama.GenerateSkillFromKeywordsAsync(keywords, ct);

        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        Directory.CreateDirectory(storageDir);
        var skillPath = Path.Combine(storageDir, "writing_skill.md");
        await File.WriteAllTextAsync(skillPath, skillContent, ct);

        novel.SkillFilePath = skillPath;
        novel.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(novel);

        return new SkillDetail(novelId, skillContent);
    }

    public async Task<PublishResult> PublishAsync(Guid userId, Guid novelId, CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var chapters = await _store.GetChaptersAsync(novelId);
        var contents = await _store.GetAllContentsAsync(novelId);

        var sortedChapters = chapters.OrderBy(c => c.ChapterNumber).ToList();
        var contentMap = contents.ToDictionary(c => c.ChapterId);

        var sb = new StringBuilder();
        sb.AppendLine($"# {novel.Title}");
        sb.AppendLine();
        if (!string.IsNullOrEmpty(novel.Genre)) sb.AppendLine($"**类型：** {novel.Genre}");
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();

        int totalTokens = 0;
        foreach (var chapter in sortedChapters)
        {
            sb.AppendLine($"## 第{chapter.ChapterNumber}章 {chapter.Title}");
            sb.AppendLine();
            if (contentMap.TryGetValue(chapter.Id, out var content) && content.Content is not null)
            {
                sb.AppendLine(content.Content);
                totalTokens += content.TokenCount ?? 0;
            }
            else
            {
                sb.AppendLine("*（本章尚未生成）*");
            }
            sb.AppendLine();
            sb.AppendLine("---");
            sb.AppendLine();
        }

        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        Directory.CreateDirectory(storageDir);
        var finalPath = Path.Combine(storageDir, "final.md");
        await File.WriteAllTextAsync(finalPath, sb.ToString(), ct);

        novel.Status = 4;
        novel.PublishedAt = DateTime.UtcNow;
        novel.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(novel);

        return new PublishResult(novelId, finalPath, sortedChapters.Count, totalTokens);
    }

    public async Task<NovelExportResult> ExportAsync(Guid userId, Guid novelId, NovelExportRequest request, CancellationToken ct)
    {
        var novel = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        var format = request.Format.Equals("txt", StringComparison.OrdinalIgnoreCase) ? "txt" : "markdown";
        var chapters = (await _store.GetChaptersAsync(novelId)).OrderBy(c => c.ChapterNumber).ToList();
        var contents = await _store.GetAllContentsAsync(novelId);
        var volumes = await _store.GetVolumesAsync(novelId);
        var contentMap = contents.ToDictionary(c => c.ChapterId);
        var sb = new StringBuilder();

        if (format == "markdown") sb.AppendLine($"# {novel.Title}\n");
        else sb.AppendLine(novel.Title + "\n");

        foreach (var volume in volumes.OrderBy(v => v.VolumeNumber))
        {
            sb.AppendLine(format == "markdown" ? $"## {volume.Name}\n" : $"{volume.Name}\n");
            foreach (var chapter in chapters.Where(c => c.ChapterNumber >= volume.ChapterStart && c.ChapterNumber <= volume.ChapterEnd))
            {
                sb.AppendLine(format == "markdown" ? $"### 第{chapter.ChapterNumber}章 {chapter.Title}\n" : $"第{chapter.ChapterNumber}章 {chapter.Title}\n");
                if (contentMap.TryGetValue(chapter.Id, out var content) && !string.IsNullOrWhiteSpace(content.Content))
                {
                    sb.AppendLine(content.Content);
                }
                sb.AppendLine();
            }
        }

        if (volumes.Count == 0)
        {
            foreach (var chapter in chapters)
            {
                sb.AppendLine(format == "markdown" ? $"## 第{chapter.ChapterNumber}章 {chapter.Title}\n" : $"第{chapter.ChapterNumber}章 {chapter.Title}\n");
                if (contentMap.TryGetValue(chapter.Id, out var content) && !string.IsNullOrWhiteSpace(content.Content))
                {
                    sb.AppendLine(content.Content);
                }
                sb.AppendLine();
            }
        }

        var storageDir = _writingSettings.ResolveExportDirectory(novelId);
        var ext = format == "txt" ? "txt" : "md";
        var fileName = $"{SanitizeFileName(novel.Title)}_{DateTime.Now:yyyyMMddHHmmss}.{ext}";
        var path = Path.GetFullPath(Path.Combine(storageDir, fileName));
        await File.WriteAllTextAsync(path, sb.ToString(), Encoding.UTF8, ct);

        var entity = new NovelExportEntity
        {
            Id = Guid.NewGuid(),
            NovelId = novelId,
            Format = format,
            FilePath = path,
            FileName = fileName,
            TotalChapters = chapters.Count,
            CreatedAt = DateTime.UtcNow
        };
        await _store.AddExportAsync(entity);
        return ToExportResult(entity);
    }

    public async Task<IReadOnlyList<NovelExportResult>> GetExportsAsync(Guid userId, Guid novelId)
    {
        _ = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        return (await _store.GetExportsAsync(novelId)).Select(ToExportResult).ToList();
    }

    public async Task<NovelExportResult?> GetExportAsync(Guid userId, Guid novelId, Guid exportId)
    {
        _ = await _store.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        var export = await _store.GetExportAsync(novelId, exportId);
        return export is null ? null : ToExportResult(export);
    }

    public async Task<NovelDailyGenerationStatsResult> GetDailyGenerationStatsAsync(
        Guid userId, int days, CancellationToken ct)
    {
        _ = ct;
        days = Math.Clamp(days, 7, 366);
        var endDate = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        var startDate = endDate.AddDays(-(days - 1));

        var counts = await _store.GetDailyChapterGenerationCountsAsync(userId, startDate, endDate);
        var countMap = counts.ToDictionary(x => x.Date, x => x.Count);

        var dayList = new List<NovelDailyGenerationStatItem>();
        for (var date = startDate; date <= endDate; date = date.AddDays(1))
        {
            dayList.Add(new NovelDailyGenerationStatItem(
                date.ToString("yyyy-MM-dd"),
                countMap.GetValueOrDefault(date, 0)));
        }

        var total = dayList.Sum(d => d.Count);
        var max = dayList.Count > 0 ? dayList.Max(d => d.Count) : 0;
        var activeDays = dayList.Count(d => d.Count > 0);

        return new NovelDailyGenerationStatsResult(dayList, total, max, activeDays);
    }

    // ─── Helpers ──────────────────────────────────────────

    private async Task SaveConsistencyReportAfterGenerationAsync(
        Guid novelId,
        Guid chapterId,
        string outlineMarkdown,
        string generatedText,
        CancellationToken ct)
    {
        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        Directory.CreateDirectory(storageDir);
        var reportPath = Path.Combine(storageDir, $"consistency_{chapterId}.md");
        var previous = await BuildPreviousChaptersAsync(novelId, chapterId, 800, ct);

        try
        {
            var consistencyReport = await _ollama.CheckChapterConsistencyAsync(
                outlineMarkdown,
                await ReadFileSafeAsync(Path.Combine(storageDir, "worldbuilding.md"), ct),
                await ReadFileSafeAsync(Path.Combine(storageDir, "character_setting.md"), ct),
                previous,
                generatedText,
                ct);
            await File.WriteAllTextAsync(reportPath, consistencyReport, ct);
        }
        catch (Exception ex) when (HttpRetryHelper.IsTransient(ex))
        {
            _logger.LogWarning(ex,
                "章节一致性检查网络异常，正文已保存 novelId={NovelId} chapterId={ChapterId}",
                novelId, chapterId);
            await File.WriteAllTextAsync(reportPath, BuildFallbackConsistencyReport(ex), ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "章节一致性检查失败，正文已保存 novelId={NovelId} chapterId={ChapterId}",
                novelId, chapterId);
            await File.WriteAllTextAsync(reportPath, BuildFallbackConsistencyReport(ex), ct);
        }
    }

    private static string BuildFallbackConsistencyReport(Exception ex) =>
        $"""
# 一致性检查报告（自动生成失败）

- 结论：需修正
- 说明：章节正文已保存，但后台一致性检查未能完成。请稍后在本章点击「一致性检查」手动重试。

## 错误信息
{ex.Message}
""";

    private static bool IsFallbackConsistencyReport(string? report) =>
        !string.IsNullOrWhiteSpace(report)
        && report.Contains("一致性检查报告（自动生成失败）", StringComparison.Ordinal);

    private async Task<string> BuildPreviousChaptersAsync(Guid novelId, Guid chapterId, int perChapterLimit, CancellationToken ct)
    {
        var chapters = (await _store.GetChaptersAsync(novelId)).OrderBy(c => c.ChapterNumber).ToList();
        var current = chapters.FirstOrDefault(c => c.Id == chapterId);
        if (current is null) return string.Empty;

        var contents = await _store.GetAllContentsAsync(novelId);
        var sb = new StringBuilder();
        foreach (var chapter in chapters.Where(c => c.ChapterNumber < current.ChapterNumber))
        {
            var content = contents.FirstOrDefault(c => c.ChapterId == chapter.Id)?.Content;
            if (string.IsNullOrWhiteSpace(content)) continue;
            sb.AppendLine($"## 第{chapter.ChapterNumber}章 {chapter.Title}");
            sb.AppendLine(content.Length > perChapterLimit ? content[..perChapterLimit] + "..." : content);
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private async Task<string> BuildContinuityContextAsync(Guid novelId, Guid chapterId, CancellationToken ct)
    {
        var chapters = (await _store.GetChaptersAsync(novelId)).OrderBy(c => c.ChapterNumber).ToList();
        var current = chapters.FirstOrDefault(c => c.Id == chapterId);
        if (current is null) return string.Empty;

        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        var sb = new StringBuilder();
        var volumes = await _store.GetVolumesAsync(novelId);
        var currentVolume = volumes.FirstOrDefault(v => current.ChapterNumber >= v.ChapterStart && current.ChapterNumber <= v.ChapterEnd);
        var previousVolume = volumes.Where(v => v.ChapterEnd < current.ChapterNumber).OrderByDescending(v => v.VolumeNumber).FirstOrDefault();
        if (previousVolume?.VolumeSkill is { Length: > 0 })
        {
            sb.AppendLine("## 上一卷 SKILL");
            sb.AppendLine(previousVolume.VolumeSkill);
        }
        if (currentVolume is not null)
        {
            sb.AppendLine("## 当前卷规划");
            sb.AppendLine($"卷名：{currentVolume.Name}");
            sb.AppendLine(currentVolume.MainPlot);
            sb.AppendLine(currentVolume.EmotionalArc);
        }

        var previousChapter = chapters.LastOrDefault(c => c.ChapterNumber < current.ChapterNumber);
        if (previousChapter is not null)
        {
            var previousSkillPath = GetChapterSkillPath(novelId, previousChapter.Id);
            if (File.Exists(previousSkillPath))
            {
                sb.AppendLine("## 上一章 SKILL");
                sb.AppendLine(await File.ReadAllTextAsync(previousSkillPath, ct));
            }
        }

        sb.AppendLine("## 前文摘要");
        sb.AppendLine(await BuildPreviousChaptersAsync(novelId, chapterId, 800, ct));
        return sb.ToString();
    }

    private static int CountCjkLikeWords(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        return text.Count(ch => !char.IsWhiteSpace(ch));
    }

    private async Task<IReadOnlyList<CharacterOllamaResult>> ResolveGeneratedCharactersAsync(
        string streamedRaw,
        string outlineMarkdown,
        string skillMarkdown,
        string frameworkCharactersMarkdown,
        CancellationToken ct)
    {
        var characters = _ollama.ParseCharactersResponse(streamedRaw);
        if (characters.Count == 0 && !IsMissingContent(streamedRaw))
        {
            characters = _ollama.ParseCharactersFromMarkdown(streamedRaw);
        }

        if (characters.Count == 0)
        {
            characters = await _ollama.GenerateCharactersAsync(outlineMarkdown, skillMarkdown, ct);
        }

        if (characters.Count == 0 && !IsMissingContent(frameworkCharactersMarkdown))
        {
            characters = _ollama.ParseCharactersFromMarkdown(frameworkCharactersMarkdown);
        }

        return characters;
    }

    private async Task PersistCharacterRelationsAsync(
        Guid novelId,
        IReadOnlyList<CharacterOllamaResult> characters,
        IReadOnlyList<NovelCharacterEntity> entities,
        string outlineMarkdown,
        CancellationToken ct)
    {
        IReadOnlyList<RelationOllamaResult> relations;
        try
        {
            relations = await _ollama.GenerateRelationsAsync(characters, outlineMarkdown, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "角色关系生成失败，将跳过关系写入 novelId={NovelId}", novelId);
            return;
        }

        var relationEntities = relations
            .Where(r => r.SourceIndex >= 0 && r.SourceIndex < entities.Count
                     && r.TargetIndex >= 0 && r.TargetIndex < entities.Count)
            .Select(r => new NovelCharacterRelationEntity
            {
                Id = Guid.NewGuid(),
                NovelId = novelId,
                CharacterAId = entities[r.SourceIndex].Id,
                CharacterBId = entities[r.TargetIndex].Id,
                RelationType = r.RelationType,
                Description = r.Description,
                Strength = Math.Clamp(r.Strength, 0, 1),
                CreatedAt = DateTime.UtcNow
            }).ToList();

        if (relationEntities.Count > 0)
        {
            await _store.AddRelationsAsync(relationEntities);
        }
    }

    private async Task SyncCharacterSettingFileAsync(
        Guid novelId,
        IReadOnlyList<NovelCharacterEntity> entities,
        CancellationToken ct)
    {
        var storageDir = Path.Combine(_options.StorageRoot, novelId.ToString());
        Directory.CreateDirectory(storageDir);
        await File.WriteAllTextAsync(
            Path.Combine(storageDir, "character_setting.md"),
            BuildCharacterSettingMarkdown(entities),
            ct);
    }

    private static string BuildCharacterSettingMarkdown(IEnumerable<NovelCharacterEntity> characters)
    {
        var sb = new StringBuilder();
        foreach (var c in characters.OrderBy(x => x.SortOrder))
        {
            sb.AppendLine($"## {c.Name}（{c.Role ?? "配角"}）");
            if (!string.IsNullOrWhiteSpace(c.Alias))
            {
                sb.AppendLine($"- 别名：{c.Alias}");
            }

            if (!string.IsNullOrWhiteSpace(c.Description))
            {
                sb.AppendLine($"- 简介：{c.Description}");
            }

            if (!string.IsNullOrWhiteSpace(c.Personality))
            {
                sb.AppendLine($"- 性格：{c.Personality}");
            }

            if (!string.IsNullOrWhiteSpace(c.Backstory))
            {
                sb.AppendLine($"- 背景：{c.Backstory}");
            }

            if (!string.IsNullOrWhiteSpace(c.Appearance))
            {
                sb.AppendLine($"- 外貌：{c.Appearance}");
            }

            if (!string.IsNullOrWhiteSpace(c.Goal))
            {
                sb.AppendLine($"- 目标：{c.Goal}");
            }

            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static bool IsMissingContent(string? text)
        => string.IsNullOrWhiteSpace(text) || text == "(无内容)";

    private static bool HasReferenceContext(string? analysisMarkdown)
        => !IsMissingContent(analysisMarkdown);

    private static string BuildCreativeUserDescription(NovelEntity novel, bool hasReference)
    {
        if (!string.IsNullOrWhiteSpace(novel.UserDescription))
        {
            return novel.UserDescription;
        }

        return hasReference
            ? "请参考范本的结构与风格进行原创创作。"
            : "请根据用户创意进行完全原创的长篇小说创作。";
    }

    private async Task<string?> GetOptionalReferenceAnalysisAsync(
        NovelEntity novel, string storageDir, CancellationToken ct)
    {
        var analysis = await ReadFileSafeAsync(Path.Combine(storageDir, "analysis.md"), ct);
        if (!IsMissingContent(analysis))
        {
            return analysis;
        }

        if (novel.SourceReferenceId.HasValue)
        {
            var refAnalysis = await ReadFileSafeAsync(
                Path.Combine(GetReferenceStorageDir(novel.SourceReferenceId.Value), "analysis.md"), ct);
            if (!IsMissingContent(refAnalysis))
            {
                return refAnalysis;
            }
        }

        return null;
    }

    private static async Task<string> ReadFileSafeAsync(string? path, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return "(无内容)";
        return await File.ReadAllTextAsync(path, ct);
    }

    private static string ComputeHash(string filePath)
    {
        using var sha256 = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        var hash = sha256.ComputeHash(stream);
        return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
    }

    private static NovelDetail ToDetail(NovelEntity e) => new(
        e.Id, e.UserId, e.Title, e.Genre, e.UserDescription,
        e.ReferenceFileName, e.OutlineFilePath, e.SkillFilePath,
        e.Status, e.SerialStatus, e.PublishMark, e.ProjectType, e.SourceReferenceId, e.StylePreset, e.ParseStatus,
        e.FictionFormat, e.AudienceGender, e.ContentTags, e.MaxWordCount,
        e.CoverImageUrl, e.CreatedAt, e.UpdatedAt, e.PublishedAt);

    private async Task<int> ComputeTotalWordCountAsync(Guid novelId)
    {
        var contents = await _store.GetAllContentsAsync(novelId);
        return contents.Sum(c => FanqieContentFormatter.CountWords(c.Content ?? string.Empty));
    }

    private static string? BuildSynopsis(NovelEntity entity)
    {
        if (!string.IsNullOrWhiteSpace(entity.UserDescription))
            return entity.UserDescription.Trim();
        if (!string.IsNullOrWhiteSpace(entity.StylePreset))
            return entity.StylePreset.Trim();
        return null;
    }

    private static NovelCharacterEntity? ResolveProtagonist(IReadOnlyList<NovelCharacterEntity> characters)
    {
        if (characters.Count == 0) return null;

        static bool IsRoleLabel(string? name) =>
            string.IsNullOrWhiteSpace(name)
            || name is "主角" or "男主角" or "女主角" or "普通大学";

        var protagonist = characters.FirstOrDefault(c =>
            c.Role?.Contains("主角", StringComparison.OrdinalIgnoreCase) == true
            && !IsRoleLabel(c.Name));
        protagonist ??= characters.FirstOrDefault(c =>
            c.Role?.Contains("主角", StringComparison.OrdinalIgnoreCase) == true);
        protagonist ??= characters.OrderBy(c => c.SortOrder).FirstOrDefault(c => !IsRoleLabel(c.Name));
        return protagonist ?? characters.OrderBy(c => c.SortOrder).FirstOrDefault();
    }

    private static string? BuildProtagonistDescription(NovelCharacterEntity? protagonist)
    {
        if (protagonist is null) return null;
        var parts = new[]
        {
            protagonist.Role,
            protagonist.Description,
            protagonist.Personality,
            protagonist.Goal
        }.Where(p => !string.IsNullOrWhiteSpace(p));
        var text = string.Join("\n", parts);
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private string GetNovelStorageDir(Guid novelId)
        => Path.Combine(_options.StorageRoot, novelId.ToString());

    private string GetReferenceStorageDir(Guid referenceId)
        => Path.Combine(_options.StorageRoot, "reference", referenceId.ToString());

    private async Task<ReferenceDetail> BuildReferenceDetailAsync(NovelEntity entity)
    {
        var chapters = await _store.GetReferenceChaptersAsync(entity.Id);
        var characters = await _store.GetCharactersAsync(entity.Id);
        var refDir = GetReferenceStorageDir(entity.Id);

        var outlinePreview = TruncatePreview(await ReadFileSafeAsync(Path.Combine(refDir, "outline.md"), CancellationToken.None));
        var worldPreview = TruncatePreview(await ReadFileSafeAsync(Path.Combine(refDir, "worldbuilding.md"), CancellationToken.None));
        var analysisPreview = TruncatePreview(await ReadFileSafeAsync(Path.Combine(refDir, "analysis.md"), CancellationToken.None));

        return new ReferenceDetail(
            entity.Id, entity.Title, entity.ParseStatus,
            chapters.Count, characters.Count, chapters.Count(c => c.IsSampled),
            outlinePreview, worldPreview, analysisPreview,
            entity.CreatedAt, entity.UpdatedAt);
    }

    private async Task<string> BuildReferenceChapterSummariesAsync(Guid referenceId, CancellationToken ct)
    {
        var chapters = await _store.GetReferenceChaptersAsync(referenceId);
        var sampled = chapters.Where(c => c.IsSampled && !string.IsNullOrWhiteSpace(c.Summary)).Take(50);
        return string.Join("\n", sampled.Select(c => $"第{c.ChapterNumber}章：{c.Summary}"));
    }

    private Task<ChapterAnalysisOllamaResult> AnalyzeReferenceChapterAsync(
        NovelReferenceChapterEntity chapter,
        string existingCharactersSummary,
        CancellationToken ct)
        => _ollama.AnalyzeChapterAsync(
            chapter.CleanedContent ?? string.Empty,
            chapter.ChapterNumber,
            existingCharactersSummary,
            ct);

    private async Task<List<CharacterProfileOllamaResult>> ApplyChapterAnalysisResultAsync(
        NovelReferenceChapterEntity chapter,
        ChapterAnalysisOllamaResult analysis,
        List<CharacterProfileOllamaResult> mergedProfiles,
        string? mergeText,
        CancellationToken ct)
    {
        chapter.Summary = analysis.Summary;
        chapter.AnalyzedAt = DateTime.UtcNow;
        await _store.UpdateReferenceChapterAsync(chapter);

        if (analysis.Characters.Count == 0) return mergedProfiles;

        return await MergeCharacterProfilesAsync(
            mergedProfiles, analysis.Characters, mergeText, ct);
    }

    private static string FormatChapterRange(IReadOnlyList<NovelReferenceChapterEntity> chapters)
    {
        if (chapters.Count == 0) return string.Empty;
        if (chapters.Count == 1) return $"第 {chapters[0].ChapterNumber} 章";

        var numbers = chapters.Select(c => c.ChapterNumber).OrderBy(n => n).ToList();
        if (numbers[^1] - numbers[0] == numbers.Count - 1)
        {
            return $"第 {numbers[0]}-{numbers[^1]} 章";
        }

        return string.Join("、", numbers.Select(n => $"第{n}章"));
    }

    private static string FormatChapterAnalysisStreamSnippet(int chapterNumber, ChapterAnalysisOllamaResult analysis)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"--- 第 {chapterNumber} 章 ---");
        if (!string.IsNullOrWhiteSpace(analysis.Summary))
        {
            var summary = analysis.Summary.Trim();
            if (summary.Length > 240)
            {
                summary = summary[..240] + "...";
            }
            sb.AppendLine($"概要: {summary}");
        }

        if (analysis.Characters.Count > 0)
        {
            var names = string.Join("、", analysis.Characters.Select(c => c.Name));
            sb.AppendLine($"人物 ({analysis.Characters.Count}): {names}");
        }
        else
        {
            sb.AppendLine("人物: （本章未提取到新人物）");
        }

        sb.AppendLine();
        return sb.ToString();
    }

    private static string BuildCharacterProfilesSummary(IReadOnlyList<CharacterProfileOllamaResult> profiles)
    {
        if (profiles.Count == 0) return "（暂无）";
        return string.Join("\n", profiles.Take(30).Select(p => $"{p.Name}（{p.Role}）：{p.PlotState}"));
    }

    private async Task<List<CharacterProfileOllamaResult>> MergeCharacterProfilesAsync(
        IReadOnlyList<CharacterProfileOllamaResult> existing,
        IReadOnlyList<CharacterProfileOllamaResult> incoming,
        string? streamedMergeText,
        CancellationToken ct)
    {
        if (incoming.Count == 0) return existing.ToList();
        if (existing.Count == 0) return incoming.ToList();

        if (!string.IsNullOrWhiteSpace(streamedMergeText))
        {
            try
            {
                var parsed = _ollama.ParseMergeCharactersResponse(streamedMergeText).ToList();
                if (parsed.Count > 0) return parsed;
                _logger.LogWarning("Merge characters stream parsed to empty list, falling back to sync merge");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Merge characters streamed JSON invalid, falling back to sync merge");
            }
        }

        try
        {
            var merged = (await _ollama.MergeCharactersAsync(existing, incoming, ct)).ToList();
            if (merged.Count > 0) return merged;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Character merge LLM canceled, applying local merge fallback");
            return LocalMergeCharacterProfiles(existing, incoming);
        }

        _logger.LogWarning("Sync character merge returned empty list, applying local merge fallback");
        return LocalMergeCharacterProfiles(existing, incoming);
    }

    private void ScheduleCharacterSyncFromChapter(Guid userId, Guid novelId, Guid chapterId, string trigger)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var novelService = scope.ServiceProvider.GetRequiredService<INovelService>();
                using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(10));
                await novelService.SyncCharactersFromChapterAsync(userId, novelId, chapterId, cts.Token);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Background character sync failed after {Trigger} for chapter {ChapterId}",
                    trigger,
                    chapterId);
            }
        });
    }

    private static List<CharacterProfileOllamaResult> LocalMergeCharacterProfiles(
        IReadOnlyList<CharacterProfileOllamaResult> existing,
        IReadOnlyList<CharacterProfileOllamaResult> incoming)
    {
        var index = new Dictionary<string, CharacterProfileOllamaResult>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in existing)
        {
            index[profile.Name] = profile;
        }

        foreach (var profile in incoming)
        {
            if (index.TryGetValue(profile.Name, out var prior))
            {
                index[profile.Name] = prior with
                {
                    Alias = prior.Alias ?? profile.Alias,
                    Role = string.IsNullOrWhiteSpace(profile.Role) ? prior.Role : profile.Role,
                    Description = PreferNonEmpty(profile.Description, prior.Description),
                    Personality = PreferNonEmpty(profile.Personality, prior.Personality),
                    Backstory = PreferNonEmpty(profile.Backstory, prior.Backstory),
                    Appearance = PreferNonEmpty(profile.Appearance, prior.Appearance),
                    Goal = PreferNonEmpty(profile.Goal, prior.Goal),
                    SpeakingStyle = PreferNonEmpty(profile.SpeakingStyle, prior.SpeakingStyle),
                    HabitualActions = PreferNonEmpty(profile.HabitualActions, prior.HabitualActions),
                    Relationships = PreferNonEmpty(profile.Relationships, prior.Relationships),
                    PlotState = PreferNonEmpty(profile.PlotState, prior.PlotState),
                    SortOrder = profile.SortOrder > 0 ? profile.SortOrder : prior.SortOrder
                };
            }
            else
            {
                index[profile.Name] = profile;
            }
        }

        return index.Values
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string PreferNonEmpty(string preferred, string fallback)
        => string.IsNullOrWhiteSpace(preferred) ? fallback : preferred;

    private static CharacterProfileOllamaResult EntityToProfile(NovelCharacterEntity entity) => new(
        entity.Name,
        entity.Alias,
        entity.Role ?? "配角",
        entity.Description ?? string.Empty,
        entity.Personality ?? string.Empty,
        entity.Backstory ?? string.Empty,
        entity.Appearance ?? string.Empty,
        entity.Goal ?? string.Empty,
        entity.SpeakingStyle ?? string.Empty,
        entity.HabitualActions ?? string.Empty,
        entity.Relationships ?? string.Empty,
        entity.PlotState ?? string.Empty,
        entity.SortOrder);

    private static void ApplyProfileToEntity(NovelCharacterEntity entity, CharacterProfileOllamaResult profile)
    {
        var normalized = NovelCharacterNormalizer.Normalize(profile);
        entity.Name = normalized.Name;
        entity.Alias = normalized.Alias;
        entity.Role = normalized.Role;
        entity.Description = PreferNonEmpty(normalized.Description, entity.Description ?? string.Empty);
        entity.Personality = PreferNonEmpty(normalized.Personality, entity.Personality ?? string.Empty);
        entity.Backstory = PreferNonEmpty(normalized.Backstory, entity.Backstory ?? string.Empty);
        entity.Appearance = PreferNonEmpty(normalized.Appearance, entity.Appearance ?? string.Empty);
        entity.Goal = PreferNonEmpty(normalized.Goal, entity.Goal ?? string.Empty);
        entity.SpeakingStyle = PreferNonEmpty(normalized.SpeakingStyle, entity.SpeakingStyle ?? string.Empty);
        entity.HabitualActions = PreferNonEmpty(normalized.HabitualActions, entity.HabitualActions ?? string.Empty);
        entity.Relationships = PreferNonEmpty(normalized.Relationships, entity.Relationships ?? string.Empty);
        entity.PlotState = PreferNonEmpty(normalized.PlotState, entity.PlotState ?? string.Empty);
        if (normalized.SortOrder > 0)
        {
            entity.SortOrder = normalized.SortOrder;
        }
    }

    private static NovelCharacterEntity CreateEntityFromProfile(Guid novelId, CharacterProfileOllamaResult profile)
    {
        var normalized = NovelCharacterNormalizer.Normalize(profile);
        return new NovelCharacterEntity
        {
            Id = Guid.NewGuid(),
            NovelId = novelId,
            Name = normalized.Name,
            Alias = normalized.Alias,
            Role = normalized.Role,
            Description = normalized.Description,
            Personality = normalized.Personality,
            Backstory = normalized.Backstory,
            Appearance = normalized.Appearance,
            Goal = normalized.Goal,
            SpeakingStyle = normalized.SpeakingStyle,
            HabitualActions = normalized.HabitualActions,
            Relationships = normalized.Relationships,
            PlotState = normalized.PlotState,
            SortOrder = normalized.SortOrder > 0 ? normalized.SortOrder : 999,
            CreatedAt = DateTime.UtcNow
        };
    }

    private async Task<List<NovelCharacterEntity>> MergeCharacterProfilesIntoStoreAsync(
        Guid novelId,
        IReadOnlyList<NovelCharacterEntity> existingEntities,
        IReadOnlyList<CharacterProfileOllamaResult> mergedProfiles,
        CancellationToken ct)
    {
        var index = existingEntities.ToDictionary(e => e.Name, StringComparer.OrdinalIgnoreCase);
        var orderedProfiles = mergedProfiles
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var sortOrder = 1;
        foreach (var profile in orderedProfiles)
        {
            if (index.TryGetValue(profile.Name, out var entity))
            {
                ApplyProfileToEntity(entity, profile with { SortOrder = sortOrder });
                entity.SortOrder = sortOrder;
                await _store.UpdateCharacterAsync(entity);
            }
            else
            {
                var created = CreateEntityFromProfile(novelId, profile with { SortOrder = sortOrder });
                created.SortOrder = sortOrder;
                await _store.AddCharactersAsync([created]);
                index[created.Name] = created;
            }

            sortOrder++;
        }

        var entities = index.Values.OrderBy(e => e.SortOrder).ThenBy(e => e.Name).ToList();
        await SyncCharacterSettingFileAsync(novelId, entities, ct);
        return entities;
    }

    private async Task<List<NovelCharacterEntity>> ReplaceCharacterProfilesAsync(
        Guid novelId,
        IReadOnlyList<CharacterProfileOllamaResult> profiles,
        CancellationToken ct)
    {
        await _store.ClearRelationsAsync(novelId);
        await _store.ClearCharactersAsync(novelId);

        var entities = new List<NovelCharacterEntity>();
        var sortOrder = 1;
        foreach (var profile in profiles
                     .OrderBy(p => p.SortOrder)
                     .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
        {
            var entity = CreateEntityFromProfile(novelId, profile with { SortOrder = sortOrder });
            entity.SortOrder = sortOrder;
            entities.Add(entity);
            sortOrder++;
        }

        if (entities.Count > 0)
        {
            await _store.AddCharactersAsync(entities);
        }

        await SyncCharacterSettingFileAsync(novelId, entities, ct);
        return entities;
    }

    private static string BuildCharacterMarkdown(CharacterProfileOllamaResult c) => $"""
# {c.Name}

## 基本信息
- 角色定位：{c.Role}
- 别名：{c.Alias ?? "无"}
- 外貌：{c.Appearance}

## 说话习惯
{c.SpeakingStyle}

## 习惯性动作
{c.HabitualActions}

## 人际关系
{c.Relationships}

## 当前剧情状态
{c.PlotState}

## 背景与动机
{c.Backstory}

## 性格
{c.Personality}

## 简介
{c.Description}

## 目标
{c.Goal}
""";

    private static string? ExtractCharacterMdField(string? mdContent, string label)
    {
        if (string.IsNullOrWhiteSpace(mdContent)) return null;
        var pattern = $@"[-\*\s]*{System.Text.RegularExpressions.Regex.Escape(label)}[：:]\s*(.+?)(?:\r?\n|$)";
        var match = System.Text.RegularExpressions.Regex.Match(mdContent, pattern, System.Text.RegularExpressions.RegexOptions.Multiline);
        var value = match.Success ? match.Groups[1].Value.Trim() : null;
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static string? ResolveCharacterRole(
        string? role, string? description, string? personality, string? plotState, string? mdContent)
    {
        if (!string.IsNullOrWhiteSpace(role)) return role.Trim();
        var fromMd = ExtractCharacterMdField(mdContent, "角色定位");
        if (!string.IsNullOrWhiteSpace(fromMd)) return fromMd;
        return NovelOllamaService.InferCharacterRole(description, personality, plotState);
    }

    private static string? TruncatePreview(string text, int max = 500)
    {
        if (string.IsNullOrWhiteSpace(text) || text == "(无内容)") return null;
        return text.Length > max ? text[..max] + "..." : text;
    }

    private static NovelVolumeItem ToVolumeItem(NovelVolumeEntity e) => new(
        e.Id, e.VolumeNumber, e.Name, e.Description, e.MainPlot, e.EmotionalArc,
        e.ChapterStart, e.ChapterEnd, e.VolumeSkill, e.Status);

    private static NovelExportResult ToExportResult(NovelExportEntity e) => new(
        e.Id, e.NovelId, e.Format, e.FilePath, e.FileName, e.TotalChapters, e.CreatedAt);

    private static string SanitizeFileName(string value)
    {
        foreach (var ch in Path.GetInvalidFileNameChars())
        {
            value = value.Replace(ch, '_');
        }
        return string.IsNullOrWhiteSpace(value) ? "novel" : value;
    }

    private async Task PersistCreativeFrameworkAsync(
        Guid userId,
        NovelEntity novel,
        Guid novelId,
        CreativeFrameworkOllamaResult framework,
        string storageDir,
        int clampedCount,
        int wordCount,
        CancellationToken ct)
    {
        Directory.CreateDirectory(storageDir);
        var outlinePath = Path.Combine(storageDir, "outline.md");
        var worldPath = Path.Combine(storageDir, "worldbuilding.md");
        var characterPath = Path.Combine(storageDir, "character_setting.md");
        var frameworkPath = Path.Combine(storageDir, "creative_framework.md");
        var skillPath = Path.Combine(storageDir, "writing_skill.md");

        await File.WriteAllTextAsync(outlinePath, framework.OutlineMarkdown, ct);
        await File.WriteAllTextAsync(worldPath, framework.WorldbuildingMarkdown, ct);
        await File.WriteAllTextAsync(characterPath, framework.CharacterMarkdown, ct);
        await File.WriteAllTextAsync(frameworkPath, framework.FrameworkMarkdown, ct);
        await File.WriteAllTextAsync(skillPath, framework.FrameworkMarkdown, ct);

        if (!string.IsNullOrWhiteSpace(framework.NewTitle))
        {
            novel.Title = framework.NewTitle;
        }

        novel.OutlineFilePath = outlinePath;
        novel.SkillFilePath = skillPath;
        novel.Status = 3;
        novel.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(novel);

        if (novel.FictionFormat == 1)
        {
            return;
        }

        var chapterEntities = framework.Chapters
            .OrderBy(c => c.ChapterNumber)
            .Take(clampedCount)
            .Select((c, index) => new NovelChapterEntity
            {
                Id = Guid.NewGuid(),
                NovelId = novelId,
                ChapterNumber = c.ChapterNumber > 0 ? c.ChapterNumber : index + 1,
                Title = c.Title,
                Description = c.Description,
                Status = 0,
                WordCountTarget = wordCount,
                SortOrder = c.ChapterNumber > 0 ? c.ChapterNumber : index + 1,
                CreatedAt = DateTime.UtcNow
            }).ToList();

        if (chapterEntities.Count > 0)
        {
            await _store.AddChaptersAsync(chapterEntities);
        }
    }

    private static string BuildConsistencyCheckPrompt(
        string outline, string world, string characters, string previous, string chapterContent) => $"""
你是小说一致性审校。请检查【待检查章节】是否违背既定大纲、世界观规则、角色性格和前文连续性。

输出 Markdown 报告，必须包含：
- 结论：通过/需修正
- 世界观一致性
- 角色一致性
- 情节连续性
- 需要修正的问题清单
- 可直接用于修订的建议

【全书大纲】：
{(outline.Length > 3000 ? outline[..3000] : outline)}

【世界观】：
{(world.Length > 2500 ? world[..2500] : world)}

【角色设定】：
{(characters.Length > 2500 ? characters[..2500] : characters)}

【前文摘要】：
{(previous.Length > 3500 ? previous[..3500] : previous)}

【待检查章节】：
{(chapterContent.Length > 7000 ? chapterContent[..7000] : chapterContent)}
""";

    private static string BuildPolishChapterPrompt(
        string chapterContent, string skill, string consistencyReport,
        int minWordCount, string? polishInstruction) => $"""
你是资深小说润色编辑。请在不改变核心剧情和角色动机的前提下，润色下面章节，降低机械感和 AI 味。

要求：
1. 保留章节主要事件、人物关系和伏笔。
2. 强化感官细节、动作链、情绪递进和自然对话。
3. 避免模板化总结、过度解释、口号式表达。
4. 润色后正文不少于 {minWordCount} 字。
5. 只输出润色后的小说正文，不要解释。

【额外润色要求】：
{polishInstruction ?? "无"}

【写作风格指南】：
{(skill.Length > 3500 ? skill[..3500] : skill)}

【一致性检查报告】：
{(consistencyReport.Length > 2500 ? consistencyReport[..2500] : consistencyReport)}

【原章节正文】：
{chapterContent}
""";

    private static bool TryApplyTypoFix(ref string content, TypoFixDecision fix)
    {
        if (string.IsNullOrWhiteSpace(fix.Original) || string.IsNullOrWhiteSpace(fix.Suggestion))
            return false;

        if (!string.IsNullOrWhiteSpace(fix.ContextSnippet)
            && content.Contains(fix.ContextSnippet, StringComparison.Ordinal))
        {
            var ctxIndex = content.IndexOf(fix.ContextSnippet, StringComparison.Ordinal);
            var searchEnd = Math.Min(content.Length, ctxIndex + fix.ContextSnippet.Length + fix.Original.Length * 3);
            var localIndex = content.IndexOf(fix.Original, ctxIndex, searchEnd - ctxIndex, StringComparison.Ordinal);
            if (localIndex >= 0)
            {
                content = string.Concat(content.AsSpan(0, localIndex), fix.Suggestion, content.AsSpan(localIndex + fix.Original.Length));
                return true;
            }
        }

        var index = content.IndexOf(fix.Original, StringComparison.Ordinal);
        if (index < 0) return false;

        content = string.Concat(content.AsSpan(0, index), fix.Suggestion, content.AsSpan(index + fix.Original.Length));
        return true;
    }

    private static double EstimateReferenceProgress(string step, int analyzedCount) => step switch
    {
        "splitting" => 5,
        "cleaning" => 15,
        "sampling" => 25,
        "chapter_analysis" => 25 + Math.Min(50, analyzedCount * 2),
        "character_merge" => 80,
        "synthesizing" => 90,
        "complete" => 100,
        _ => 0
    };
}
