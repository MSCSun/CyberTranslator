using CyberTranslator.Infrastructure.Abstractions;
using System.Text.Json;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Drama;

public interface IDramaService
{
    Task<DramaProjectDetail> CreateProjectAsync(Guid userId, CreateDramaProjectRequest request, CancellationToken ct);
    Task<IReadOnlyList<DramaProjectSummary>> ListProjectsAsync(Guid userId, int page, int pageSize, CancellationToken ct);
    Task<DramaProjectDetail?> GetProjectAsync(Guid userId, Guid projectId, CancellationToken ct);
    Task<DramaProjectDetail?> UpdateProjectAsync(Guid userId, Guid projectId, UpdateDramaProjectRequest request, CancellationToken ct);
    Task<bool> DeleteProjectAsync(Guid userId, Guid projectId, CancellationToken ct);

    Task<DramaEpisodeDetail> CreateEpisodeAsync(Guid userId, Guid projectId, CreateDramaEpisodeRequest request, CancellationToken ct);
    Task<DramaEpisodeDetail?> GetEpisodeAsync(Guid userId, Guid projectId, Guid episodeId, CancellationToken ct);
    Task<DramaEpisodeDetail?> UpdateEpisodeAsync(Guid userId, Guid projectId, Guid episodeId, UpdateDramaEpisodeRequest request, CancellationToken ct);
    Task<bool> DeleteEpisodeAsync(Guid userId, Guid projectId, Guid episodeId, CancellationToken ct);

    Task<DramaGenerationJobSummary> QueueScriptGenerationAsync(
        Guid userId, Guid projectId, Guid episodeId, GenerateDramaScriptRequest request, CancellationToken ct);
    Task<DramaGenerationJobSummary> QueueStoryboardGenerationAsync(
        Guid userId, Guid projectId, Guid episodeId, GenerateDramaStoryboardRequest request, CancellationToken ct);
    Task<DramaGenerationJobSummary> QueueCharacterSheetAsync(
        Guid userId, Guid projectId, Guid episodeId, GenerateDramaCharactersRequest request, CancellationToken ct);
    Task<DramaGenerationJobSummary> QueueCharacterPortraitsAsync(
        Guid userId, Guid projectId, Guid episodeId, GenerateDramaCharacterPortraitsRequest request, CancellationToken ct);
    Task<DramaGenerationJobSummary> QueueKeyframesAsync(
        Guid userId, Guid projectId, Guid episodeId, GenerateDramaKeyframesRequest request, CancellationToken ct);
    Task<DramaGenerationJobSummary> QueueMotionAsync(
        Guid userId, Guid projectId, Guid episodeId, GenerateDramaMotionRequest request, CancellationToken ct);
    Task<DramaGenerationJobSummary> QueueRenderAsync(
        Guid userId, Guid projectId, Guid episodeId, RenderDramaEpisodeRequest request, CancellationToken ct);

    Task<DramaGenerationJobSummary?> GetJobAsync(Guid userId, Guid jobId, CancellationToken ct);
    Task ProcessPendingJobsAsync(CancellationToken ct);
    Task<bool> CancelJobAsync(Guid userId, Guid jobId, CancellationToken ct);

    Task<(Stream Stream, string ContentType, string FileName)?> OpenVideoAsync(
        Guid userId, Guid projectId, Guid episodeId, CancellationToken ct);
    Task<(Stream Stream, string ContentType, string FileName)?> OpenAssetAsync(
        Guid userId, Guid projectId, Guid episodeId, string relativePath, CancellationToken ct);
    Task<DramaEpisodeDetail?> DeleteEpisodeAssetAsync(
        Guid userId, Guid projectId, Guid episodeId, string relativePath, CancellationToken ct);
    Task<DramaEpisodeDetail?> ClearEpisodeVideoAsync(
        Guid userId, Guid projectId, Guid episodeId, CancellationToken ct);
    Task<string?> ExportScriptMarkdownAsync(Guid userId, Guid projectId, Guid episodeId, CancellationToken ct);
    Task<DramaMaterialManifest?> GetMaterialsManifestAsync(Guid userId, Guid projectId, Guid episodeId, CancellationToken ct);
    Task<(Stream Stream, string FileName)?> OpenMaterialsZipAsync(
        Guid userId, Guid projectId, Guid episodeId, int? shotIndex, CancellationToken ct);

    Task<IReadOnlyList<DramaProviderItem>> ListProvidersAsync(Guid userId, CancellationToken ct);
    Task<DramaProviderItem> UpsertProviderAsync(Guid userId, Guid? providerId, UpsertDramaProviderRequest request, CancellationToken ct);
    Task<bool> DeleteProviderAsync(Guid userId, Guid providerId, CancellationToken ct);
}

public sealed class DramaService : IDramaService
{
    private readonly IDramaStore _store;
    private readonly IDramaScriptService _scriptService;
    private readonly IDramaSkillService _skillService;
    private readonly IDramaComposeService _composeService;
    private readonly DramaProviderRouter _providerRouter;
    private readonly IDramaTtsService _ttsService;
    private readonly IDramaBgmService _bgmService;
    private readonly IDramaSfxService _sfxService;
    private readonly IDramaAssetExportService _assetExport;
    private readonly IDramaProgressNotifier _notifier;
    private readonly DramaJobRegistry _jobRegistry;
    private readonly INovelService _novelService;
    private readonly DramaOptions _options;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<DramaService> _logger;

    public DramaService(
        IDramaStore store,
        IDramaScriptService scriptService,
        IDramaSkillService skillService,
        IDramaComposeService composeService,
        DramaProviderRouter providerRouter,
        IDramaTtsService ttsService,
        IDramaBgmService bgmService,
        IDramaSfxService sfxService,
        IDramaAssetExportService assetExport,
        IDramaProgressNotifier notifier,
        DramaJobRegistry jobRegistry,
        INovelService novelService,
        IOptions<DramaOptions> options,
        IWebHostEnvironment environment,
        ILogger<DramaService> logger)
    {
        _store = store;
        _scriptService = scriptService;
        _skillService = skillService;
        _composeService = composeService;
        _providerRouter = providerRouter;
        _ttsService = ttsService;
        _bgmService = bgmService;
        _sfxService = sfxService;
        _assetExport = assetExport;
        _notifier = notifier;
        _jobRegistry = jobRegistry;
        _novelService = novelService;
        _options = options.Value;
        _environment = environment;
        _logger = logger;
    }

    public async Task<DramaProjectDetail> CreateProjectAsync(Guid userId, CreateDramaProjectRequest request, CancellationToken ct)
    {
        var novel = await _novelService.GetProjectAsync(userId, request.NovelId)
            ?? throw new InvalidOperationException("所选小说不存在。");
        var skillId = await _skillService.ResolveProjectSkillIdAsync(userId, request.SkillId, ct);
        var now = DateTime.UtcNow;
        var project = new DramaProjectEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = request.Title.Trim(),
            NovelId = request.NovelId,
            ChapterFromId = request.ChapterFromId,
            ChapterToId = request.ChapterToId,
            SkillId = skillId,
            Description = request.Description?.Trim(),
            ContextSummary = request.ContextSummary?.Trim(),
            Status = DramaProjectStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now
        };
        await _store.CreateProjectAsync(project);
        EnsureProjectDirectory(project.Id);
        return (await GetProjectAsync(userId, project.Id, ct))!;
    }

    public async Task<IReadOnlyList<DramaProjectSummary>> ListProjectsAsync(Guid userId, int page, int pageSize, CancellationToken ct)
    {
        var projects = await _store.ListProjectsAsync(userId, page, pageSize);
        var result = new List<DramaProjectSummary>();
        foreach (var p in projects)
        {
            var episodes = await _store.ListEpisodesAsync(p.Id);
            var novel = await _novelService.GetProjectAsync(userId, p.NovelId);
            var skillName = p.SkillId.HasValue
                ? (await _skillService.GetAsync(userId, p.SkillId.Value, ct))?.Name
                : null;
            result.Add(new DramaProjectSummary(
                p.Id, p.Title, p.NovelId, novel?.Title, p.SkillId, skillName, p.Status,
                episodes.Count, episodes.Count(e => e.Status == DramaEpisodeStatus.Ready),
                p.CreatedAt, p.UpdatedAt));
        }

        return result;
    }

    public async Task<DramaProjectDetail?> GetProjectAsync(Guid userId, Guid projectId, CancellationToken ct)
    {
        var project = await _store.FindProjectAsync(userId, projectId);
        if (project is null) return null;
        var episodes = await _store.ListEpisodesAsync(projectId);
        var novel = await _novelService.GetProjectAsync(userId, project.NovelId);
        var skillName = project.SkillId.HasValue
            ? (await _skillService.GetAsync(userId, project.SkillId.Value, ct))?.Name
            : null;
        return new DramaProjectDetail(
            project.Id, project.UserId, project.Title, project.NovelId, novel?.Title,
            project.ChapterFromId, project.ChapterToId, project.SkillId, skillName,
            project.Description, project.ContextSummary, project.Status,
            project.CreatedAt, project.UpdatedAt,
            episodes.Select(MapEpisodeSummary).ToList());
    }

    public async Task<DramaProjectDetail?> UpdateProjectAsync(
        Guid userId, Guid projectId, UpdateDramaProjectRequest request, CancellationToken ct)
    {
        var project = await _store.FindProjectAsync(userId, projectId);
        if (project is null) return null;
        if (!string.IsNullOrWhiteSpace(request.Title)) project.Title = request.Title.Trim();
        if (request.ChapterFromId.HasValue) project.ChapterFromId = request.ChapterFromId;
        if (request.ChapterToId.HasValue) project.ChapterToId = request.ChapterToId;
        if (request.Description is not null) project.Description = request.Description.Trim();
        if (request.ContextSummary is not null) project.ContextSummary = request.ContextSummary.Trim();
        if (request.Status.HasValue) project.Status = request.Status.Value;
        if (request.SkillId.HasValue)
        {
            project.SkillId = await _skillService.ResolveProjectSkillIdAsync(userId, request.SkillId, ct);
        }

        project.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateProjectAsync(project);
        return await GetProjectAsync(userId, projectId, ct);
    }

    public Task<bool> DeleteProjectAsync(Guid userId, Guid projectId, CancellationToken ct) =>
        _store.DeleteProjectAsync(userId, projectId);

    public async Task<DramaEpisodeDetail> CreateEpisodeAsync(
        Guid userId, Guid projectId, CreateDramaEpisodeRequest request, CancellationToken ct)
    {
        if (await _store.FindProjectAsync(userId, projectId) is null)
        {
            throw new InvalidOperationException("项目不存在。");
        }

        var episodes = await _store.ListEpisodesAsync(projectId);
        var now = DateTime.UtcNow;
        var episode = new DramaEpisodeEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            Title = request.Title.Trim(),
            TargetDurationSeconds = request.TargetDurationSeconds ?? _options.DefaultEpisodeDurationSeconds,
            Status = DramaEpisodeStatus.Draft,
            SortOrder = episodes.Count + 1,
            CreatedAt = now,
            UpdatedAt = now
        };
        await _store.CreateEpisodeAsync(episode);
        EnsureEpisodeDirectory(projectId, episode.Id);
        return (await GetEpisodeAsync(userId, projectId, episode.Id, ct))!;
    }

    public async Task<DramaEpisodeDetail?> GetEpisodeAsync(Guid userId, Guid projectId, Guid episodeId, CancellationToken ct)
    {
        if (await _store.FindProjectAsync(userId, projectId) is null) return null;
        var episode = await _store.FindEpisodeAsync(projectId, episodeId);
        if (episode is null) return null;
        var activeJob = await _store.FindActiveJobForEpisodeAsync(episodeId);
        return MapEpisodeDetail(episode, activeJob);
    }

    public async Task<DramaEpisodeDetail?> UpdateEpisodeAsync(
        Guid userId, Guid projectId, Guid episodeId, UpdateDramaEpisodeRequest request, CancellationToken ct)
    {
        if (await _store.FindProjectAsync(userId, projectId) is null) return null;
        var episode = await _store.FindEpisodeAsync(projectId, episodeId);
        if (episode is null) return null;

        if (!string.IsNullOrWhiteSpace(request.Title)) episode.Title = request.Title.Trim();
        if (request.TargetDurationSeconds.HasValue)
        {
            episode.TargetDurationSeconds = Math.Clamp(request.TargetDurationSeconds.Value, 30, 300);
        }

        if (request.Script is not null)
        {
            episode.ScriptJson = DramaScriptJson.Serialize(request.Script);
        }

        episode.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateEpisodeAsync(episode);
        return await GetEpisodeAsync(userId, projectId, episodeId, ct);
    }

    public Task<bool> DeleteEpisodeAsync(Guid userId, Guid projectId, Guid episodeId, CancellationToken ct) =>
        _store.DeleteEpisodeAsync(projectId, episodeId);

    public Task<DramaGenerationJobSummary> QueueScriptGenerationAsync(
        Guid userId, Guid projectId, Guid episodeId, GenerateDramaScriptRequest request, CancellationToken ct) =>
        QueueJobAsync(userId, projectId, episodeId, DramaJobType.Script, "Script",
            new DramaJobSubmitPayload(
                DramaJobType.Script, request.SourceChapterId, request.ExtraHint, "Script", false, false, null,
                Temperature: request.Temperature, MaxShots: request.MaxShots), ct);

    public Task<DramaGenerationJobSummary> QueueStoryboardGenerationAsync(
        Guid userId, Guid projectId, Guid episodeId, GenerateDramaStoryboardRequest request, CancellationToken ct) =>
        QueueJobAsync(userId, projectId, episodeId, DramaJobType.Storyboard, "Script",
            new DramaJobSubmitPayload(
                DramaJobType.Storyboard, null, request.ExtraHint, "Script", false, false, null,
                Temperature: request.Temperature, MaxShots: request.MaxShots), ct);

    public Task<DramaGenerationJobSummary> QueueCharacterSheetAsync(
        Guid userId, Guid projectId, Guid episodeId, GenerateDramaCharactersRequest request, CancellationToken ct) =>
        QueueJobAsync(userId, projectId, episodeId, DramaJobType.CharacterSheet, "Script",
            new DramaJobSubmitPayload(
                DramaJobType.CharacterSheet, null, request.ExtraHint, "Script", false, false, null,
                Temperature: request.Temperature), ct);

    public async Task<DramaGenerationJobSummary> QueueCharacterPortraitsAsync(
        Guid userId, Guid projectId, Guid episodeId, GenerateDramaCharacterPortraitsRequest request, CancellationToken ct)
    {
        var resolved = await _providerRouter.ResolveAsync(userId, request.ProviderName, DramaProviderPurpose.Image, ct);
        var payload = new DramaJobSubmitPayload(
            DramaJobType.CharacterPortrait, null, null, resolved.ProviderLabel, false, false, null,
            request.CharacterName, null, null, null, request.AspectRatio, request.ImageSize);
        return await QueueJobAsync(userId, projectId, episodeId, DramaJobType.CharacterPortrait, resolved.ProviderLabel, payload, ct);
    }

    public async Task<DramaGenerationJobSummary> QueueKeyframesAsync(
        Guid userId, Guid projectId, Guid episodeId, GenerateDramaKeyframesRequest request, CancellationToken ct)
    {
        var resolved = await _providerRouter.ResolveAsync(userId, request.ProviderName, DramaProviderPurpose.Image, ct);
        var payload = new DramaJobSubmitPayload(
            DramaJobType.Keyframe, null, null, resolved.ProviderLabel, false, false, null,
            null, request.ShotIndexes, null, null, request.AspectRatio, request.ImageSize, request.ClipDurationSec);
        return await QueueJobAsync(userId, projectId, episodeId, DramaJobType.Keyframe, resolved.ProviderLabel, payload, ct);
    }

    public async Task<DramaGenerationJobSummary> QueueMotionAsync(
        Guid userId, Guid projectId, Guid episodeId, GenerateDramaMotionRequest request, CancellationToken ct)
    {
        // 动态镜头使用用途=Video 的生成模型（如即梦 Seedance）
        var resolved = await _providerRouter.ResolveAsync(
            userId, request.ProviderName, DramaProviderPurpose.Video, ct);
        var payload = new DramaJobSubmitPayload(
            DramaJobType.Motion, null, null, resolved.ProviderLabel, false, false, null,
            null, request.ShotIndexes, null, null, request.AspectRatio, null, request.ClipDurationSec, request.GenerateAudio);
        return await QueueJobAsync(userId, projectId, episodeId, DramaJobType.Motion, resolved.ProviderLabel, payload, ct);
    }

    public async Task<DramaGenerationJobSummary> QueueRenderAsync(
        Guid userId, Guid projectId, Guid episodeId, RenderDramaEpisodeRequest request, CancellationToken ct)
    {
        var resolved = await _providerRouter.ResolveAsync(userId, request.ProviderName ?? "Demo", DramaProviderPurpose.Image, ct);
        var payload = new DramaJobSubmitPayload(
            DramaJobType.Render,
            null,
            null,
            resolved.ProviderLabel,
            request.EnableTts,
            request.EnableBgm,
            request.BgmMusicProjectId,
            EnableSfx: request.EnableSfx,
            AutoMatchBgm: request.AutoMatchBgm,
            MaterialsOnly: request.MaterialsOnly);
        return await QueueJobAsync(userId, projectId, episodeId, DramaJobType.Render, resolved.ProviderLabel, payload, ct);
    }

    public async Task<DramaGenerationJobSummary?> GetJobAsync(Guid userId, Guid jobId, CancellationToken ct)
    {
        var job = await _store.FindJobAsync(userId, jobId);
        return job is null ? null : MapJobSummary(job);
    }

    public async Task ProcessPendingJobsAsync(CancellationToken ct)
    {
        var jobs = await _store.ListPendingJobsAsync(20);
        foreach (var job in jobs)
        {
            if (job.Status is DramaJobStatus.Completed or DramaJobStatus.Failed or DramaJobStatus.Cancelled)
            {
                continue;
            }

            try
            {
                await ProcessSingleJobAsync(job, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Drama job {JobId} failed", job.Id);
                await FailJobAsync(job, ex.Message, ct);
            }
        }
    }

    public async Task<bool> CancelJobAsync(Guid userId, Guid jobId, CancellationToken ct)
    {
        var job = await _store.FindJobAsync(userId, jobId);
        if (job is null) return false;
        if (job.Status is DramaJobStatus.Completed or DramaJobStatus.Failed) return false;

        _jobRegistry.TryCancel(jobId);
        job.Status = DramaJobStatus.Cancelled;
        job.UpdatedAt = DateTime.UtcNow;
        job.CompletedAt = DateTime.UtcNow;
        await _store.UpdateJobAsync(job);
        return true;
    }

    public async Task<(Stream Stream, string ContentType, string FileName)?> OpenVideoAsync(
        Guid userId, Guid projectId, Guid episodeId, CancellationToken ct)
    {
        if (await _store.FindProjectAsync(userId, projectId) is null) return null;
        var episode = await _store.FindEpisodeAsync(projectId, episodeId);
        if (episode is null || string.IsNullOrWhiteSpace(episode.VideoPath)) return null;

        var fullPath = ResolveStoragePath(episode.VideoPath);
        if (!File.Exists(fullPath)) return null;
        return (File.OpenRead(fullPath), "video/mp4", Path.GetFileName(fullPath));
    }

    public async Task<(Stream Stream, string ContentType, string FileName)?> OpenAssetAsync(
        Guid userId, Guid projectId, Guid episodeId, string relativePath, CancellationToken ct)
    {
        if (await _store.FindProjectAsync(userId, projectId) is null) return null;
        if (await _store.FindEpisodeAsync(projectId, episodeId) is null) return null;
        if (string.IsNullOrWhiteSpace(relativePath) || relativePath.Contains("..", StringComparison.Ordinal))
        {
            return null;
        }

        var episodeDir = Path.GetFullPath(GetEpisodeDirectory(projectId, episodeId));
        if (!episodeDir.EndsWith(Path.DirectorySeparatorChar))
        {
            episodeDir += Path.DirectorySeparatorChar;
        }

        var normalizedRel = relativePath.Trim().Replace('\\', '/').TrimStart('/');
        var fullPath = Path.GetFullPath(Path.Combine(episodeDir, normalizedRel.Replace('/', Path.DirectorySeparatorChar)));
        if (!fullPath.StartsWith(episodeDir, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
        {
            return null;
        }

        var ext = Path.GetExtension(fullPath).ToLowerInvariant();
        var contentType = ext switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".mp4" => "video/mp4",
            ".webm" => "video/webm",
            ".wav" => "audio/wav",
            ".mp3" => "audio/mpeg",
            ".srt" => "application/x-subrip",
            ".json" => "application/json",
            ".md" => "text/markdown",
            _ => "application/octet-stream"
        };
        return (File.OpenRead(fullPath), contentType, Path.GetFileName(fullPath));
    }

    public async Task<DramaEpisodeDetail?> DeleteEpisodeAssetAsync(
        Guid userId, Guid projectId, Guid episodeId, string relativePath, CancellationToken ct)
    {
        if (await _store.FindProjectAsync(userId, projectId) is null) return null;
        var episode = await _store.FindEpisodeAsync(projectId, episodeId);
        if (episode is null) return null;
        if (string.IsNullOrWhiteSpace(relativePath) || relativePath.Contains("..", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("非法资产路径。");
        }

        var episodeDir = GetEpisodeDirectory(projectId, episodeId);
        var fullPath = Path.GetFullPath(Path.Combine(episodeDir, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        if (!fullPath.StartsWith(episodeDir, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("非法资产路径。");
        }

        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        var script = DramaScriptJson.Deserialize(episode.ScriptJson);
        if (script is not null)
        {
            var norm = relativePath.Replace('\\', '/');
            var characters = script.Characters.Select(c =>
            {
                var refs = (c.ReferenceImagePaths ?? Array.Empty<string>())
                    .Where(p => !string.Equals(p.Replace('\\', '/'), norm, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                return c with { ReferenceImagePaths = refs };
            }).ToList();

            var shots = script.Shots.Select(s =>
            {
                var kf = s.KeyframePath?.Replace('\\', '/');
                var clip = s.ClipPath?.Replace('\\', '/');
                var clearKf = string.Equals(kf, norm, StringComparison.OrdinalIgnoreCase);
                var clearClip = string.Equals(clip, norm, StringComparison.OrdinalIgnoreCase);
                if (!clearKf && !clearClip) return s;
                return s with
                {
                    KeyframePath = clearKf ? null : s.KeyframePath,
                    ClipPath = clearClip || clearKf ? null : s.ClipPath
                };
            }).ToList();

            episode.ScriptJson = DramaScriptJson.Serialize(new DramaScriptDocument(script.Synopsis, characters, shots));
        }

        var shotRows = await _store.ListShotsAsync(episodeId);
        foreach (var row in shotRows)
        {
            var kf = row.KeyframePath?.Replace('\\', '/');
            if (kf is not null &&
                (kf.EndsWith(relativePath.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase)
                 || string.Equals(kf, relativePath.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase)
                 || string.Equals(Path.GetFullPath(kf), fullPath, StringComparison.OrdinalIgnoreCase)))
            {
                row.KeyframePath = null;
                row.ClipPath = null;
                row.UpdatedAt = DateTime.UtcNow;
            }
        }

        await _store.DeleteShotsAsync(episodeId);
        if (shotRows.Count > 0) await _store.UpsertShotsAsync(shotRows);

        episode.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateEpisodeAsync(episode);
        return await GetEpisodeAsync(userId, projectId, episodeId, ct);
    }

    public async Task<DramaEpisodeDetail?> ClearEpisodeVideoAsync(
        Guid userId, Guid projectId, Guid episodeId, CancellationToken ct)
    {
        if (await _store.FindProjectAsync(userId, projectId) is null) return null;
        var episode = await _store.FindEpisodeAsync(projectId, episodeId);
        if (episode is null) return null;

        if (!string.IsNullOrWhiteSpace(episode.VideoPath))
        {
            var videoFull = ResolveStoragePath(episode.VideoPath);
            if (File.Exists(videoFull)) File.Delete(videoFull);
        }

        if (!string.IsNullOrWhiteSpace(episode.SubtitlePath))
        {
            var srtFull = ResolveStoragePath(episode.SubtitlePath);
            if (File.Exists(srtFull)) File.Delete(srtFull);
        }

        episode.VideoPath = null;
        episode.SubtitlePath = null;
        episode.Status = DramaEpisodeStatus.Draft;
        episode.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateEpisodeAsync(episode);
        return await GetEpisodeAsync(userId, projectId, episodeId, ct);
    }

    public async Task<string?> ExportScriptMarkdownAsync(Guid userId, Guid projectId, Guid episodeId, CancellationToken ct)
    {
        var episode = await GetEpisodeAsync(userId, projectId, episodeId, ct);
        if (episode?.Script is null) return null;
        return DramaScriptJson.ToMarkdown(episode.Script);
    }

    public Task<DramaMaterialManifest?> GetMaterialsManifestAsync(
        Guid userId, Guid projectId, Guid episodeId, CancellationToken ct) =>
        _assetExport.BuildManifestAsync(userId, projectId, episodeId, ct);

    public Task<(Stream Stream, string FileName)?> OpenMaterialsZipAsync(
        Guid userId, Guid projectId, Guid episodeId, int? shotIndex, CancellationToken ct) =>
        _assetExport.OpenMaterialsZipAsync(userId, projectId, episodeId, shotIndex, ct);

    public async Task<IReadOnlyList<DramaProviderItem>> ListProvidersAsync(Guid userId, CancellationToken ct)
    {
        var items = await _store.ListProvidersAsync(userId);
        return items.Select(MapProviderItem).ToList();
    }

    public async Task<DramaProviderItem> UpsertProviderAsync(
        Guid userId, Guid? providerId, UpsertDramaProviderRequest request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var entity = providerId.HasValue
            ? await _store.FindProviderAsync(userId, providerId.Value)
            : null;
        entity ??= new DramaProviderEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CreatedAt = now
        };

        entity.ProviderName = request.ProviderName.Trim();
        entity.Purpose = DramaProviderPurpose.Normalize(request.Purpose);
        entity.ApiBaseUrl = request.ApiBaseUrl.Trim();
        if (!string.IsNullOrWhiteSpace(request.ApiKey)) entity.ApiKey = request.ApiKey.Trim();
        if (!string.IsNullOrWhiteSpace(request.ApiSecret)) entity.ApiSecret = request.ApiSecret.Trim();
        entity.ModelName = request.ModelName?.Trim();
        entity.IsEnabled = request.IsEnabled;
        entity.Priority = request.Priority;
        entity.TimeoutSeconds = request.TimeoutSeconds;
        entity.UpdatedAt = now;
        await _store.UpsertProviderAsync(entity);
        return MapProviderItem(entity);
    }

    public Task<bool> DeleteProviderAsync(Guid userId, Guid providerId, CancellationToken ct) =>
        _store.DeleteProviderAsync(userId, providerId);

    private async Task<DramaGenerationJobSummary> QueueJobAsync(
        Guid userId,
        Guid projectId,
        Guid episodeId,
        int jobType,
        string providerLabel,
        DramaJobSubmitPayload payload,
        CancellationToken ct)
    {
        if (await _store.FindProjectAsync(userId, projectId) is null)
        {
            throw new InvalidOperationException("项目不存在。");
        }

        var episode = await _store.FindEpisodeAsync(projectId, episodeId)
            ?? throw new InvalidOperationException("剧集不存在。");

        var active = await _store.FindActiveJobForEpisodeAsync(episodeId);
        if (active is not null)
        {
            throw new InvalidOperationException("该剧集已有进行中的任务。");
        }

        var now = DateTime.UtcNow;
        var job = new DramaGenerationJobEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ProjectId = projectId,
            EpisodeId = episodeId,
            JobType = jobType,
            ProviderName = providerLabel,
            SubmitPayloadJson = JsonSerializer.Serialize(payload),
            Status = DramaJobStatus.Pending,
            Progress = 0.02,
            CurrentStep = "queued",
            CreatedAt = now,
            UpdatedAt = now
        };
        await _store.CreateJobAsync(job);

        episode.Status = DramaEpisodeStatus.Generating;
        episode.LastError = null;
        episode.UpdatedAt = now;
        await _store.UpdateEpisodeAsync(episode);

        var summary = MapJobSummary(job);
        await _notifier.NotifyJobStartedAsync(userId, summary, ct);
        return summary;
    }

    private async Task ProcessSingleJobAsync(DramaGenerationJobEntity job, CancellationToken ct)
    {
        if (job.Status == DramaJobStatus.Pending)
        {
            job.Status = DramaJobStatus.Running;
            job.CurrentStep = "starting";
            job.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateJobAsync(job);
        }

        var effectiveType = DramaJobType.Normalize(job.JobType, job.ProviderName);
        switch (effectiveType)
        {
            case DramaJobType.Script:
                await ProcessScriptJobAsync(job, ct);
                break;
            case DramaJobType.Storyboard:
                await ProcessStoryboardJobAsync(job, ct);
                break;
            case DramaJobType.CharacterSheet:
                await ProcessCharacterSheetJobAsync(job, ct);
                break;
            case DramaJobType.CharacterPortrait:
                await ProcessCharacterPortraitJobAsync(job, ct);
                break;
            case DramaJobType.Keyframe:
                await ProcessKeyframeJobAsync(job, ct);
                break;
            case DramaJobType.Motion:
                await ProcessMotionJobAsync(job, ct);
                break;
            case DramaJobType.Render:
                await ProcessRenderJobAsync(job, ct);
                break;
            default:
                throw new InvalidOperationException($"未知任务类型：{job.JobType}");
        }
    }

    private async Task ProcessScriptJobAsync(DramaGenerationJobEntity job, CancellationToken ct)
    {
        var payload = DeserializePayload(job);
        var project = await _store.FindProjectAsync(job.UserId, job.ProjectId)
            ?? throw new InvalidOperationException("项目不存在。");
        var episode = await _store.FindEpisodeAsync(job.ProjectId, job.EpisodeId)
            ?? throw new InvalidOperationException("剧集不存在。");

        job.CurrentStep = "generating_script";
        job.Progress = 0.2;
        await _store.UpdateJobAsync(job);
        await NotifyProgressAsync(job, "正在调用 AI 生成剧本…", ct);

        var doc = await _scriptService.GenerateScriptAsync(
            job.UserId, project, episode, payload.SourceChapterId, payload.ExtraHint, ct,
            payload.Temperature, payload.MaxShots);

        episode.ScriptJson = DramaScriptJson.Serialize(doc);
        episode.Status = DramaEpisodeStatus.Draft;
        episode.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateEpisodeAsync(episode);
        await NotifyProgressAsync(job, "剧本已生成并入库", ct, assetKind: "script", scriptUpdated: true, progress: 0.95);

        await CompleteJobAsync(job, ct);
    }

    private async Task ProcessStoryboardJobAsync(DramaGenerationJobEntity job, CancellationToken ct)
    {
        var payload = DeserializePayload(job);
        var project = await _store.FindProjectAsync(job.UserId, job.ProjectId)
            ?? throw new InvalidOperationException("项目不存在。");
        var episode = await _store.FindEpisodeAsync(job.ProjectId, job.EpisodeId)
            ?? throw new InvalidOperationException("剧集不存在。");

        var existing = DramaScriptJson.Deserialize(episode.ScriptJson)
            ?? throw new InvalidOperationException("请先生成剧本再细化分镜。");

        job.CurrentStep = "refining_storyboard";
        job.Progress = 0.3;
        await _store.UpdateJobAsync(job);
        await NotifyProgressAsync(job, "正在细化分镜脚本…", ct);

        var doc = await _scriptService.RefineStoryboardAsync(
            job.UserId, project, episode, existing, payload.ExtraHint, ct,
            payload.Temperature, payload.MaxShots);

        episode.ScriptJson = DramaScriptJson.Serialize(doc);
        episode.Status = DramaEpisodeStatus.Draft;
        episode.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateEpisodeAsync(episode);
        await NotifyProgressAsync(job, $"分镜已更新（{doc.Shots.Count} 镜）并入库", ct, assetKind: "script", scriptUpdated: true, progress: 0.95);

        await CompleteJobAsync(job, ct);
    }

    private async Task ProcessCharacterSheetJobAsync(DramaGenerationJobEntity job, CancellationToken ct)
    {
        var payload = DeserializePayload(job);
        var project = await _store.FindProjectAsync(job.UserId, job.ProjectId)
            ?? throw new InvalidOperationException("项目不存在。");
        var episode = await _store.FindEpisodeAsync(job.ProjectId, job.EpisodeId)
            ?? throw new InvalidOperationException("剧集不存在。");

        var existing = DramaScriptJson.Deserialize(episode.ScriptJson)
            ?? throw new InvalidOperationException("请先生成剧本再生成人物表。");

        job.CurrentStep = "generating_characters";
        job.Progress = 0.3;
        await _store.UpdateJobAsync(job);
        await NotifyProgressAsync(job, "正在生成人物表…", ct);

        var doc = await _scriptService.GenerateCharacterSheetAsync(
            job.UserId, project, episode, existing, payload.ExtraHint, ct, payload.Temperature);

        episode.ScriptJson = DramaScriptJson.Serialize(doc);
        episode.Status = DramaEpisodeStatus.Draft;
        episode.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateEpisodeAsync(episode);
        await NotifyProgressAsync(job, $"人物表已入库（{doc.Characters.Count} 人）", ct, assetKind: "script", scriptUpdated: true, progress: 0.95);

        await CompleteJobAsync(job, ct);
    }

    private async Task ProcessCharacterPortraitJobAsync(DramaGenerationJobEntity job, CancellationToken ct)
    {
        var payload = DeserializePayload(job);
        var project = await _store.FindProjectAsync(job.UserId, job.ProjectId)
            ?? throw new InvalidOperationException("项目不存在。");
        var episode = await _store.FindEpisodeAsync(job.ProjectId, job.EpisodeId)
            ?? throw new InvalidOperationException("剧集不存在。");

        var script = DramaScriptJson.Deserialize(episode.ScriptJson)
            ?? throw new InvalidOperationException("请先生成人物表。");
        if (script.Characters.Count == 0)
        {
            throw new InvalidOperationException("人物表为空，请先生成人物表。");
        }

        var resolved = await _providerRouter.ResolveAsync(job.UserId, payload.ProviderName, DramaProviderPurpose.Image, ct);
        var hints = await _skillService.ResolveVisualHintsAsync(job.UserId, project.SkillId, ct);
        var stylePrefix = DramaPromptBuilder.BuildStylePrefix(hints.VisualStylePrefix);
        var episodeDir = GetEpisodeDirectory(job.ProjectId, job.EpisodeId);
        Directory.CreateDirectory(episodeDir);

        var characters = script.Characters.ToList();
        if (!string.IsNullOrWhiteSpace(payload.CharacterName))
        {
            characters = characters
                .Where(c => c.Name.Equals(payload.CharacterName, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (characters.Count == 0)
            {
                throw new InvalidOperationException($"未找到角色：{payload.CharacterName}");
            }
        }

        var updated = script.Characters.ToList();
        var total = characters.Count * (1 + DramaPromptBuilder.EmotionKeys.Length);
        var done = 0;
        var useI2i = false;

        foreach (var character in characters)
        {
            var folder = DramaPromptBuilder.SafeCharacterFolderName(character.Name);
            var charDir = Path.Combine(episodeDir, "characters", folder);
            Directory.CreateDirectory(charDir);
            var refPaths = new List<string>();
            var seed = StableSeed(job.EpisodeId, character.Name);

            job.CurrentStep = $"portrait_{character.Name}";
            job.Progress = 0.1 + 0.8 * done / Math.Max(1, total);
            await _store.UpdateJobAsync(job);
            await NotifyProgressAsync(job, $"正在生成 {character.Name} 主设定图…", ct, characterName: character.Name);

            var portraitPrompt = DramaPromptBuilder.BuildPortraitPrompt(stylePrefix, character);
            var portraitReq = BuildShotRequest(0, portraitPrompt, stylePrefix, resolved, null, seed, payload);
            var portrait = await resolved.Provider.GenerateKeyframeAsync(portraitReq, resolved.ApiKey, ct);
            var portraitPath = Path.Combine(charDir, "portrait.png");
            CopyAsset(portrait.LocalPath, portraitPath);
            var portraitRel = $"characters/{folder}/portrait.png";
            refPaths.Add(portraitRel);
            done++;

            var partial = character with { ReferenceImagePaths = refPaths.ToList() };
            var pIdx = updated.FindIndex(c => c.Name.Equals(character.Name, StringComparison.OrdinalIgnoreCase));
            if (pIdx >= 0) updated[pIdx] = partial;
            episode.ScriptJson = DramaScriptJson.Serialize(new DramaScriptDocument(script.Synopsis, updated, script.Shots));
            episode.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateEpisodeAsync(episode);
            await NotifyProgressAsync(
                job,
                $"{character.Name} 主设定图已入库",
                ct,
                assetKind: "portrait",
                relativePath: portraitRel,
                characterName: character.Name,
                scriptUpdated: true);

            string? refForI2i = File.Exists(portraitPath) ? portraitPath : null;
            foreach (var emotion in DramaPromptBuilder.EmotionKeys)
            {
                job.CurrentStep = $"emotion_{character.Name}_{emotion}";
                job.Progress = 0.1 + 0.8 * done / Math.Max(1, total);
                await _store.UpdateJobAsync(job);
                await NotifyProgressAsync(
                    job,
                    $"正在生成 {character.Name} 情绪「{emotion}」…",
                    ct,
                    characterName: character.Name);

                var emoPrompt = DramaPromptBuilder.BuildEmotionPrompt(stylePrefix, character, emotion);
                var emoReq = BuildShotRequest(done, emoPrompt, stylePrefix, resolved, refForI2i, seed, payload);
                if (refForI2i is not null) useI2i = true;
                var emoAsset = await resolved.Provider.GenerateKeyframeAsync(emoReq, resolved.ApiKey, ct);
                var emoPath = Path.Combine(charDir, $"emotion_{emotion}.png");
                CopyAsset(emoAsset.LocalPath, emoPath);
                var emoRel = $"characters/{folder}/emotion_{emotion}.png";
                refPaths.Add(emoRel);
                done++;

                var emoPartial = character with { ReferenceImagePaths = refPaths.ToList() };
                var eIdx = updated.FindIndex(c => c.Name.Equals(character.Name, StringComparison.OrdinalIgnoreCase));
                if (eIdx >= 0) updated[eIdx] = emoPartial;
                episode.ScriptJson = DramaScriptJson.Serialize(new DramaScriptDocument(script.Synopsis, updated, script.Shots));
                episode.UpdatedAt = DateTime.UtcNow;
                await _store.UpdateEpisodeAsync(episode);
                await NotifyProgressAsync(
                    job,
                    $"{character.Name} 情绪「{emotion}」已入库",
                    ct,
                    assetKind: "emotion",
                    relativePath: emoRel,
                    characterName: character.Name,
                    scriptUpdated: true);
            }

            var enriched = character with { ReferenceImagePaths = refPaths };
            var idx = updated.FindIndex(c => c.Name.Equals(character.Name, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) updated[idx] = enriched;
        }

        var doc = new DramaScriptDocument(script.Synopsis, updated, script.Shots);
        episode.ScriptJson = DramaScriptJson.Serialize(doc);
        episode.Status = DramaEpisodeStatus.Draft;
        episode.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateEpisodeAsync(episode);

        job.CurrentStep = useI2i ? "completed_i2i" : "completed_t2i";
        await CompleteJobAsync(job, ct);
    }

    private async Task ProcessKeyframeJobAsync(DramaGenerationJobEntity job, CancellationToken ct)
    {
        var payload = DeserializePayload(job);
        var project = await _store.FindProjectAsync(job.UserId, job.ProjectId)
            ?? throw new InvalidOperationException("项目不存在。");
        var episode = await _store.FindEpisodeAsync(job.ProjectId, job.EpisodeId)
            ?? throw new InvalidOperationException("剧集不存在。");

        var script = DramaScriptJson.Deserialize(episode.ScriptJson)
            ?? throw new InvalidOperationException("剧本为空，无法出图。");

        var resolved = await _providerRouter.ResolveAsync(job.UserId, payload.ProviderName, DramaProviderPurpose.Image, ct);
        var hints = await _skillService.ResolveVisualHintsAsync(job.UserId, project.SkillId, ct);
        var stylePrefix = DramaPromptBuilder.BuildStylePrefix(hints.VisualStylePrefix);
        var episodeDir = GetEpisodeDirectory(job.ProjectId, job.EpisodeId);
        Directory.CreateDirectory(episodeDir);

        var shots = script.Shots.ToList();
        if (payload.ShotIndexes is { Count: > 0 })
        {
            var set = payload.ShotIndexes.ToHashSet();
            shots = shots.Where(s => set.Contains(s.Index)).ToList();
            if (shots.Count == 0)
            {
                throw new InvalidOperationException("未匹配到指定镜号。");
            }
        }

        var doc = script;
        var shotEntities = (await _store.ListShotsAsync(job.EpisodeId)).ToList();
        var total = shots.Count;
        var idx = 0;

        foreach (var shot in shots)
        {
            idx++;
            job.Progress = 0.1 + 0.8 * idx / total;
            job.CurrentStep = $"keyframe_{shot.Index}";
            job.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateJobAsync(job);
            await NotifyProgressAsync(job, $"正在生成第 {shot.Index} 镜分镜图…", ct, shotIndex: shot.Index);

            var shotDir = Path.Combine(episodeDir, "shots", shot.Index.ToString("000"));
            Directory.CreateDirectory(shotDir);

            var visualPrompt = DramaPromptBuilder.BuildShotPrompt(stylePrefix, doc, shot);
            var refPath = ResolvePrimaryCharacterReference(episodeDir, doc, shot);
            var seed = StableSeed(job.EpisodeId, $"shot-{shot.Index}");
            var req = BuildShotRequest(shot.Index, visualPrompt, stylePrefix, resolved, refPath, seed, payload);
            var asset = await resolved.Provider.GenerateKeyframeAsync(req, resolved.ApiKey, ct);
            var dest = Path.Combine(shotDir, "frame.png");
            CopyAsset(asset.LocalPath, dest);
            var rel = $"shots/{shot.Index:000}/frame.png";
            doc = DramaScriptJson.WithShotKeyframe(doc, shot.Index, rel);

            episode.ScriptJson = DramaScriptJson.Serialize(doc);
            episode.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateEpisodeAsync(episode);

            var existingEntity = shotEntities.FirstOrDefault(s => s.ShotIndex == shot.Index);
            if (existingEntity is null)
            {
                shotEntities.Add(new DramaShotEntity
                {
                    Id = Guid.NewGuid(),
                    EpisodeId = job.EpisodeId,
                    ShotIndex = shot.Index,
                    KeyframePath = rel,
                    ClipPath = null,
                    DurationSec = shot.DurationSec,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existingEntity.KeyframePath = rel;
                existingEntity.ClipPath = null;
                existingEntity.DurationSec = shot.DurationSec;
                existingEntity.UpdatedAt = DateTime.UtcNow;
            }

            // 重生分镜图时清空旧动态镜头
            doc = DramaScriptJson.WithShotClip(doc, shot.Index, null);

            await NotifyProgressAsync(
                job,
                $"第 {shot.Index} 镜分镜图已入库",
                ct,
                assetKind: "keyframe",
                relativePath: rel,
                shotIndex: shot.Index,
                scriptUpdated: true);
        }

        episode.ScriptJson = DramaScriptJson.Serialize(doc);
        episode.Status = DramaEpisodeStatus.Draft;
        episode.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateEpisodeAsync(episode);
        await _store.DeleteShotsAsync(job.EpisodeId);
        await _store.UpsertShotsAsync(shotEntities);

        await CompleteJobAsync(job, ct);
    }

    private async Task ProcessMotionJobAsync(DramaGenerationJobEntity job, CancellationToken ct)
    {
        var payload = DeserializePayload(job);
        var episode = await _store.FindEpisodeAsync(job.ProjectId, job.EpisodeId)
            ?? throw new InvalidOperationException("剧集不存在。");
        var script = DramaScriptJson.Deserialize(episode.ScriptJson)
            ?? throw new InvalidOperationException("剧本为空，无法生成动态镜头。");

        var resolved = await _providerRouter.ResolveAsync(
            job.UserId, payload.ProviderName, DramaProviderPurpose.Video, ct);

        var episodeDir = GetEpisodeDirectory(job.ProjectId, job.EpisodeId);
        Directory.CreateDirectory(episodeDir);

        var filter = payload.ShotIndexes is { Count: > 0 }
            ? script.Shots.Where(s => payload.ShotIndexes.Contains(s.Index)).ToList()
            : script.Shots.ToList();
        if (filter.Count == 0)
        {
            throw new InvalidOperationException("没有可处理的分镜。");
        }

        var missing = filter
            .Where(s => string.IsNullOrWhiteSpace(s.KeyframePath)
                        || !File.Exists(ResolveEpisodeAsset(episodeDir, s.KeyframePath!)))
            .Select(s => s.Index)
            .ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException($"请先生成分镜图。缺少关键帧的镜号：{string.Join(",", missing)}");
        }

        var stylePrefix = script.Synopsis;
        var projectForStyle = await _store.FindProjectAsync(job.UserId, job.ProjectId);
        if (projectForStyle is not null)
        {
            var hints = await _skillService.ResolveVisualHintsAsync(job.UserId, projectForStyle.SkillId, ct);
            stylePrefix = DramaPromptBuilder.BuildStylePrefix(hints.VisualStylePrefix);
        }
        var doc = script;
        var shotEntities = (await _store.ListShotsAsync(job.EpisodeId)).ToList();
        var total = filter.Count;
        var idx = 0;

        await NotifyProgressAsync(
            job,
            $"使用视频模型 {resolved.ProviderLabel}/{resolved.ModelName ?? "default"} 生成动态…",
            ct);

        foreach (var shot in filter)
        {
            idx++;
            job.Progress = 0.1 + 0.8 * idx / total;
            job.CurrentStep = $"motion_{shot.Index}";
            job.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateJobAsync(job);
            await NotifyProgressAsync(
                job,
                $"正在调用 {resolved.ProviderLabel} 生成第 {shot.Index} 镜动态…",
                ct,
                shotIndex: shot.Index);

            var keyframeFull = ResolveEpisodeAsset(episodeDir, shot.KeyframePath!);
            var shotDir = Path.Combine(episodeDir, "shots", shot.Index.ToString("000"));
            Directory.CreateDirectory(shotDir);
            var clipFull = Path.Combine(shotDir, "clip.mp4");

            var motionPrompt = DramaPromptBuilder.BuildShotPrompt(stylePrefix, doc, shot);
            if (!string.IsNullOrWhiteSpace(shot.CameraMove))
            {
                motionPrompt += $" Camera move: {shot.CameraMove}.";
            }

            var seed = StableSeed(job.EpisodeId, $"motion-{shot.Index}");
            var duration = payload.ClipDurationSec ?? shot.DurationSec;
            var req = BuildShotRequest(shot.Index, motionPrompt, stylePrefix, resolved, keyframeFull, seed, payload, duration);

            var usedFallback = false;
            string? providerError = null;
            try
            {
                var clip = await resolved.Provider.GenerateClipAsync(req, resolved.ApiKey, keyframeFull, ct);
                if (string.IsNullOrWhiteSpace(clip.LocalPath) || !File.Exists(clip.LocalPath))
                {
                    throw new InvalidOperationException("视频 Provider 未返回可用文件。");
                }

                var ext = Path.GetExtension(clip.LocalPath).ToLowerInvariant();
                if (ext is ".mp4" or ".webm" or ".mov")
                {
                    File.Copy(clip.LocalPath, clipFull, true);
                }
                else
                {
                    // Provider 只回了静帧时，用 Ken Burns 兜底成片
                    usedFallback = true;
                    await _composeService.CreateMotionClipAsync(
                        clip.LocalPath, clipFull, shot.DurationSec, shot.CameraMove, ct);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                providerError = ex.Message;
                _logger.LogWarning(ex, "Video provider failed for shot {Index}, fallback Ken Burns", shot.Index);
                usedFallback = true;
                await NotifyProgressAsync(
                    job,
                    $"第 {shot.Index} 镜视频模型失败：{TruncateMessage(ex.Message, 160)}，改用本地动态兜底…",
                    ct,
                    shotIndex: shot.Index);
                try
                {
                    await _composeService.CreateMotionClipAsync(
                        keyframeFull, clipFull, shot.DurationSec, shot.CameraMove, ct);
                }
                catch (Exception fallbackEx) when (fallbackEx is not OperationCanceledException)
                {
                    throw new InvalidOperationException(
                        $"第 {shot.Index} 镜动态生成失败。视频模型：{providerError}；本地兜底：{fallbackEx.Message}",
                        fallbackEx);
                }
            }

            var clipRel = $"shots/{shot.Index:000}/clip.mp4";
            doc = DramaScriptJson.WithShotClip(doc, shot.Index, clipRel);
            episode.ScriptJson = DramaScriptJson.Serialize(doc);
            episode.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateEpisodeAsync(episode);

            var entity = shotEntities.FirstOrDefault(s => s.ShotIndex == shot.Index);
            if (entity is null)
            {
                shotEntities.Add(new DramaShotEntity
                {
                    Id = Guid.NewGuid(),
                    EpisodeId = job.EpisodeId,
                    ShotIndex = shot.Index,
                    KeyframePath = shot.KeyframePath,
                    ClipPath = clipRel,
                    DurationSec = shot.DurationSec,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            }
            else
            {
                entity.KeyframePath = shot.KeyframePath;
                entity.ClipPath = clipRel;
                entity.DurationSec = shot.DurationSec;
                entity.UpdatedAt = DateTime.UtcNow;
            }

            await NotifyProgressAsync(
                job,
                usedFallback
                    ? $"第 {shot.Index} 镜动态已入库（本地兜底）"
                    : $"第 {shot.Index} 镜动态已入库（{resolved.ProviderLabel}）",
                ct,
                assetKind: "clip",
                relativePath: clipRel,
                shotIndex: shot.Index,
                scriptUpdated: true);
        }

        episode.ScriptJson = DramaScriptJson.Serialize(doc);
        episode.Status = DramaEpisodeStatus.Draft;
        episode.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateEpisodeAsync(episode);
        await _store.DeleteShotsAsync(job.EpisodeId);
        await _store.UpsertShotsAsync(shotEntities);
        await CompleteJobAsync(job, ct);
    }

    private async Task ProcessRenderJobAsync(DramaGenerationJobEntity job, CancellationToken ct)
    {
        var payload = DeserializePayload(job);
        var project = await _store.FindProjectAsync(job.UserId, job.ProjectId)
            ?? throw new InvalidOperationException("项目不存在。");
        var episode = await _store.FindEpisodeAsync(job.ProjectId, job.EpisodeId)
            ?? throw new InvalidOperationException("剧集不存在。");

        var script = DramaScriptJson.Deserialize(episode.ScriptJson)
            ?? throw new InvalidOperationException("剧本为空，无法渲染。");

        var episodeDir = GetEpisodeDirectory(job.ProjectId, job.EpisodeId);
        Directory.CreateDirectory(episodeDir);

        var missing = script.Shots
            .Where(s => string.IsNullOrWhiteSpace(s.KeyframePath) || !File.Exists(ResolveEpisodeAsset(episodeDir, s.KeyframePath!)))
            .Select(s => s.Index)
            .ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException($"请先生成分镜图。缺少关键帧的镜号：{string.Join(",", missing)}");
        }

        var composeInputs = new List<DramaComposeShotInput>();
        var shotEntities = new List<DramaShotEntity>();
        var total = script.Shots.Count;
        var idx = 0;

        foreach (var shot in script.Shots)
        {
            idx++;
            job.Progress = 0.1 + 0.7 * idx / total;
            job.CurrentStep = $"compose_shot_{shot.Index}";
            job.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateJobAsync(job);
            await NotifyProgressAsync(job, $"正在组装第 {shot.Index} 镜…", ct, shotIndex: shot.Index);

            var hasClip = !string.IsNullOrWhiteSpace(shot.ClipPath)
                          && File.Exists(ResolveEpisodeAsset(episodeDir, shot.ClipPath!));
            var mediaRel = hasClip ? shot.ClipPath! : shot.KeyframePath!;
            var localPath = ResolveEpisodeAsset(episodeDir, mediaRel);
            var isVideo = hasClip || mediaRel.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase);

            string? audioPath = null;
            string? audioRel = null;
            if (payload.EnableTts)
            {
                var text = shot.Narration;
                if (string.IsNullOrWhiteSpace(text) && shot.Dialogue?.Count > 0)
                {
                    text = string.Join(" ", shot.Dialogue.Select(d => d.Text));
                }

                var voice = script.Characters.FirstOrDefault(c =>
                    shot.CharacterNames?.Any(n => n.Equals(c.Name, StringComparison.OrdinalIgnoreCase)) == true)?.VoiceHint;

                audioPath = await _ttsService.SynthesizeAsync(
                    job.UserId, text ?? "", voice, Path.Combine(episodeDir, "audio"), shot.Index, ct);
                audioRel = DramaAssetExportService.RelTts(shot.Index);
            }

            string? sfxPath = null;
            if (payload.EnableSfx)
            {
                sfxPath = await _sfxService.CreateSfxAsync(
                    shot.Sfx, shot.DurationSec, Path.Combine(episodeDir, "sfx"), shot.Index, ct);
            }

            var isClimax = IsClimaxShot(shot, shot.Index, total);
            var subtitle = BuildSubtitle(shot);
            composeInputs.Add(new DramaComposeShotInput(
                shot.Index, localPath, isVideo, shot.DurationSec, subtitle, audioPath, sfxPath, isClimax));

            shotEntities.Add(new DramaShotEntity
            {
                Id = Guid.NewGuid(),
                EpisodeId = job.EpisodeId,
                ShotIndex = shot.Index,
                KeyframePath = shot.KeyframePath,
                ClipPath = hasClip ? shot.ClipPath : null,
                AudioPath = audioRel ?? audioPath,
                DurationSec = shot.DurationSec,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }

        await _store.DeleteShotsAsync(job.EpisodeId);
        await _store.UpsertShotsAsync(shotEntities);

        // 素材源模式：只出各镜 TTS/SFX，不拼接成片
        if (payload.MaterialsOnly)
        {
            await File.WriteAllTextAsync(
                Path.Combine(episodeDir, "materials-readme.txt"),
                "本集已按「仅出素材」生成各镜配音/音效。请使用「下载素材库」导出 ZIP，在剪辑软件中自行拼接。",
                ct);

            episode.Status = DramaEpisodeStatus.Ready;
            episode.LastError = null;
            episode.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateEpisodeAsync(episode);

            job.CurrentStep = "materials_ready";
            job.Progress = 1;
            await NotifyProgressAsync(job, "素材已就绪（未拼接成片），可下载素材库", ct, progress: 1);
            await CompleteJobAsync(job, ct, episode.Id);
            return;
        }

        job.CurrentStep = "composing";
        job.Progress = 0.85;
        await _store.UpdateJobAsync(job);
        await NotifyProgressAsync(job, "正在合成成片…", ct);

        await _composeService.WriteSubtitlesAsync(job.EpisodeId, script, episodeDir, ct);
        var finalPath = await _composeService.ComposeEpisodeAsync(
            job.ProjectId, job.EpisodeId, composeInputs, episodeDir, ct);

        if (payload.EnableBgm)
        {
            await NotifyProgressAsync(job, "正在智能匹配并混入 BGM…", ct, progress: 0.92);

            // AutoMatchBgm=true：按剧本情绪匹配；false 则优先用户指定项目
            var (matchedId, bgmPath, reason) = await _bgmService.AutoMatchAsync(
                job.UserId,
                script,
                payload.AutoMatchBgm ? null : payload.BgmMusicProjectId,
                ct);

            if (string.IsNullOrWhiteSpace(bgmPath) && payload.BgmMusicProjectId.HasValue)
            {
                bgmPath = await _bgmService.ResolveBgmPathAsync(job.UserId, payload.BgmMusicProjectId, ct);
            }

            if (!string.IsNullOrWhiteSpace(bgmPath) && File.Exists(bgmPath))
            {
                var hasClimax = composeInputs.Any(c => c.IsClimax);
                var volume = hasClimax ? 0.18 : 0.12;
                finalPath = await _composeService.MixBgmAsync(finalPath, bgmPath, episodeDir, ct, volume);
                _logger.LogInformation(
                    "BGM 已混入 project={ProjectId} reason={Reason} volume={Vol}",
                    matchedId, reason ?? "指定/兜底", volume);
            }
            else
            {
                _logger.LogWarning("BGM 未找到可用音轨，跳过混音。");
            }
        }

        await _store.DeleteShotsAsync(job.EpisodeId);
        await _store.UpsertShotsAsync(shotEntities);

        var finalName = Path.GetFileName(finalPath);
        episode.VideoPath = BuildRelativePath(job.ProjectId, job.EpisodeId, finalName);
        episode.SubtitlePath = BuildRelativePath(job.ProjectId, job.EpisodeId, "subtitles.srt");
        episode.Status = DramaEpisodeStatus.Ready;
        episode.LastError = null;
        episode.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateEpisodeAsync(episode);

        job.CurrentStep = "completed";
        job.Progress = 1;
        await CompleteJobAsync(job, ct, episode.Id);
    }

    private static DramaShotRequest BuildShotRequest(
        int index,
        string prompt,
        string stylePrefix,
        ResolvedDramaProvider resolved,
        string? referenceImagePath,
        long? seed,
        DramaJobSubmitPayload? media = null,
        double? durationOverride = null) =>
        new(
            index,
            prompt,
            durationOverride ?? media?.ClipDurationSec ?? 8,
            stylePrefix,
            resolved.ApiBaseUrl,
            resolved.ModelName,
            referenceImagePath,
            resolved.ApiSecret,
            seed,
            media?.AspectRatio,
            media?.ImageSize,
            media?.GenerateAudio);

    private static string? ResolvePrimaryCharacterReference(
        string episodeDir,
        DramaScriptDocument script,
        DramaScriptShot shot)
    {
        var names = shot.CharacterNames ?? Array.Empty<string>();
        foreach (var name in names)
        {
            var character = script.Characters.FirstOrDefault(c =>
                c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            var first = character?.ReferenceImagePaths?.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(first)) continue;
            var full = ResolveEpisodeAsset(episodeDir, first);
            if (File.Exists(full)) return full;
        }

        return null;
    }

    private static string ResolveEpisodeAsset(string episodeDir, string relativePath)
    {
        if (Path.IsPathRooted(relativePath) && File.Exists(relativePath)) return relativePath;
        return Path.GetFullPath(Path.Combine(episodeDir, relativePath.Replace('/', Path.DirectorySeparatorChar)));
    }

    private static void CopyAsset(string? source, string dest)
    {
        if (string.IsNullOrWhiteSpace(source) || !File.Exists(source))
        {
            throw new InvalidOperationException("出图 Provider 未返回可用文件。");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        File.Copy(source, dest, true);
    }

    private static long StableSeed(Guid episodeId, string key)
    {
        unchecked
        {
            var hash = episodeId.GetHashCode();
            foreach (var ch in key)
            {
                hash = (hash * 31) + ch;
            }

            return Math.Abs(hash);
        }
    }

    private Task NotifyProgressAsync(
        DramaGenerationJobEntity job,
        string message,
        CancellationToken ct,
        string? assetKind = null,
        string? relativePath = null,
        int? shotIndex = null,
        string? characterName = null,
        bool scriptUpdated = false,
        double? progress = null)
    {
        if (progress.HasValue) job.Progress = progress.Value;
        return _notifier.NotifyJobProgressAsync(
            job.UserId,
            new DramaJobProgressEvent(
                job.Id,
                job.EpisodeId,
                job.Progress,
                job.CurrentStep,
                message,
                assetKind,
                relativePath,
                shotIndex,
                characterName,
                scriptUpdated),
            ct);
    }

    private async Task CompleteJobAsync(DramaGenerationJobEntity job, CancellationToken ct, Guid? episodeId = null)
    {
        job.Status = DramaJobStatus.Completed;
        job.Progress = 1;
        job.CompletedAt = DateTime.UtcNow;
        job.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateJobAsync(job);

        var epId = episodeId ?? job.EpisodeId;
        var effective = DramaJobType.Normalize(job.JobType, job.ProviderName);
        var videoUrl = effective == DramaJobType.Render
            ? $"/api/drama/projects/{job.ProjectId}/episodes/{epId}/video"
            : null;
        await NotifyProgressAsync(job, "任务完成，结果已保存", ct, scriptUpdated: true, progress: 1);
        await _notifier.NotifyJobCompletedAsync(job.UserId, job.Id, epId, videoUrl, ct);
    }

    private async Task FailJobAsync(DramaGenerationJobEntity job, string message, CancellationToken ct)
    {
        job.Status = DramaJobStatus.Failed;
        job.ErrorMessage = message;
        job.CompletedAt = DateTime.UtcNow;
        job.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateJobAsync(job);

        var episode = await _store.FindEpisodeAsync(job.ProjectId, job.EpisodeId);
        if (episode is not null)
        {
            episode.Status = DramaEpisodeStatus.Failed;
            episode.LastError = message;
            episode.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateEpisodeAsync(episode);
        }

        await _notifier.NotifyJobFailedAsync(job.UserId, job.Id, message, ct);
    }

    private static DramaJobSubmitPayload DeserializePayload(DramaGenerationJobEntity job)
    {
        if (string.IsNullOrWhiteSpace(job.SubmitPayloadJson))
        {
            return new DramaJobSubmitPayload(job.JobType, null, null, job.ProviderName, false, false, null);
        }

        return JsonSerializer.Deserialize<DramaJobSubmitPayload>(job.SubmitPayloadJson)
            ?? new DramaJobSubmitPayload(job.JobType, null, null, job.ProviderName, false, false, null);
    }

    private static string BuildSubtitle(DramaScriptShot shot)
    {
        if (!string.IsNullOrWhiteSpace(shot.Narration)) return shot.Narration;
        if (shot.Dialogue?.Count > 0) return shot.Dialogue[0].Text;
        return $"镜头 {shot.Index}";
    }

    /// <summary>后 40% 镜头或含紧张/恐怖关键词的镜头视为高潮，加强音效与 BGM。</summary>
    private static bool IsClimaxShot(DramaScriptShot shot, int index, int total)
    {
        if (total > 0 && index > total * 0.6) return true;
        var blob = $"{shot.Narration}|{shot.Sfx}|{shot.VisualPrompt}|{shot.CameraMove}";
        return blob.Contains("紧张", StringComparison.OrdinalIgnoreCase)
               || blob.Contains("恐惧", StringComparison.OrdinalIgnoreCase)
               || blob.Contains("惊", StringComparison.OrdinalIgnoreCase)
               || blob.Contains("高潮", StringComparison.OrdinalIgnoreCase)
               || blob.Contains("心跳", StringComparison.OrdinalIgnoreCase)
               || blob.Contains("尖叫", StringComparison.OrdinalIgnoreCase)
               || blob.Contains("逃", StringComparison.OrdinalIgnoreCase)
               || blob.Contains("horror", StringComparison.OrdinalIgnoreCase)
               || blob.Contains("suspense", StringComparison.OrdinalIgnoreCase);
    }

    private DramaEpisodeSummary MapEpisodeSummary(DramaEpisodeEntity e)
    {
        var script = DramaScriptJson.Deserialize(e.ScriptJson);
        return new DramaEpisodeSummary(
            e.Id, e.ProjectId, e.Title, e.TargetDurationSeconds, e.Status,
            !string.IsNullOrWhiteSpace(e.VideoPath),
            script?.Shots.Count ?? 0,
            e.CreatedAt, e.UpdatedAt);
    }

    private DramaEpisodeDetail MapEpisodeDetail(DramaEpisodeEntity e, DramaGenerationJobEntity? job) =>
        new(
            e.Id, e.ProjectId, e.Title, e.TargetDurationSeconds,
            DramaScriptJson.Deserialize(e.ScriptJson),
            e.Status,
            string.IsNullOrWhiteSpace(e.VideoPath) ? null : $"/api/drama/projects/{e.ProjectId}/episodes/{e.Id}/video",
            e.LastError,
            job is null ? null : MapJobSummary(job),
            e.CreatedAt, e.UpdatedAt);

    private static DramaGenerationJobSummary MapJobSummary(DramaGenerationJobEntity job) =>
        new(job.Id, job.EpisodeId, DramaJobType.Normalize(job.JobType, job.ProviderName), job.ProviderName, job.Status,
            job.Progress, job.CurrentStep, job.ErrorMessage, job.CreatedAt, job.CompletedAt);

    private static DramaProviderItem MapProviderItem(DramaProviderEntity entity) =>
        new(entity.Id, entity.ProviderName, DramaProviderPurpose.Normalize(entity.Purpose), entity.ApiBaseUrl, entity.ModelName,
            MaskApiKey(entity.ApiKey), !string.IsNullOrWhiteSpace(entity.ApiSecret), entity.IsEnabled, entity.Priority,
            entity.TimeoutSeconds, entity.CreatedAt);

    private static string? MaskApiKey(string? apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || apiKey.Length <= 8) return apiKey;
        return apiKey[..4] + "****" + apiKey[^4..];
    }

    private static string TruncateMessage(string? text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var t = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return t.Length <= max ? t : t[..max] + "…";
    }

    private void EnsureProjectDirectory(Guid projectId) =>
        Directory.CreateDirectory(GetProjectDirectory(projectId));

    private void EnsureEpisodeDirectory(Guid projectId, Guid episodeId) =>
        Directory.CreateDirectory(GetEpisodeDirectory(projectId, episodeId));

    private string GetProjectDirectory(Guid projectId) =>
        Path.Combine(ResolveStorageRoot(), projectId.ToString("N"));

    private string GetEpisodeDirectory(Guid projectId, Guid episodeId) =>
        Path.Combine(GetProjectDirectory(projectId), episodeId.ToString("N"));

    private string ResolveStorageRoot()
    {
        if (Path.IsPathRooted(_options.StorageRoot)) return _options.StorageRoot;
        return Path.GetFullPath(Path.Combine(_environment.ContentRootPath, _options.StorageRoot));
    }

    private string ResolveStoragePath(string relativePath) =>
        Path.GetFullPath(Path.Combine(ResolveStorageRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar)));

    private static string BuildRelativePath(Guid projectId, Guid episodeId, string fileName) =>
        $"{projectId:N}/{episodeId:N}/{fileName}";
}
