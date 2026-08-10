using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace CyberTranslator.Api.Services.Music;

public interface IMusicService
{
    Task<MusicProjectDetail> CreateProjectAsync(Guid userId, CreateMusicProjectRequest request, CancellationToken ct);
    Task<IReadOnlyList<MusicProjectSummary>> ListProjectsAsync(Guid userId, int page, int pageSize, CancellationToken ct);
    Task<MusicProjectDetail?> GetProjectAsync(Guid userId, Guid projectId, CancellationToken ct);
    Task<MusicProjectDetail?> UpdateProjectAsync(Guid userId, Guid projectId, UpdateMusicProjectRequest request, CancellationToken ct);
    Task<bool> DeleteProjectAsync(Guid userId, Guid projectId, CancellationToken ct);

    Task<MusicTrackDetail> CreateTrackAsync(Guid userId, Guid projectId, CreateMusicTrackRequest request, CancellationToken ct);
    Task<MusicTrackDetail?> GetTrackAsync(Guid userId, Guid projectId, Guid trackId, CancellationToken ct);
    Task<MusicTrackDetail?> UpdateTrackAsync(Guid userId, Guid projectId, Guid trackId, UpdateMusicTrackRequest request, CancellationToken ct);
    Task<bool> DeleteTrackAsync(Guid userId, Guid projectId, Guid trackId, CancellationToken ct);

    Task<MusicGenerationJobSummary> StartGenerationAsync(
        Guid userId,
        Guid projectId,
        Guid trackId,
        GenerateMusicTrackRequest request,
        CancellationToken ct);

    Task<MusicGenerationJobSummary?> GetJobAsync(Guid userId, Guid jobId, CancellationToken ct);
    Task ProcessPendingJobsAsync(CancellationToken ct);
    Task<bool> CancelJobAsync(Guid userId, Guid jobId, CancellationToken ct);

    Task<(Stream Stream, string ContentType, string FileName)?> OpenAudioAsync(
        Guid userId,
        Guid projectId,
        Guid trackId,
        CancellationToken ct);

    Task<MusicTrackDetail?> TrimTrackAsync(
        Guid userId,
        Guid projectId,
        Guid trackId,
        TrimMusicTrackRequest request,
        CancellationToken ct);

    Task<MusicTrackDetail?> GenerateFromNovelChapterAsync(
        Guid userId,
        Guid projectId,
        Guid novelId,
        Guid chapterId,
        CancellationToken ct);

    Task<IReadOnlyList<MusicProviderItem>> ListProvidersAsync(Guid userId, CancellationToken ct);
    Task<MusicProviderItem> UpsertProviderAsync(Guid userId, Guid? providerId, UpsertMusicProviderRequest request, CancellationToken ct);
    Task<bool> DeleteProviderAsync(Guid userId, Guid providerId, CancellationToken ct);

    Task<MusicSunoDefaultsResponse> GetSunoDefaultsAsync(
        Guid userId,
        Guid projectId,
        Guid trackId,
        CancellationToken ct);
}

public sealed class MusicService : IMusicService
{
    private readonly IMusicStore _store;
    private readonly MusicProviderRouter _providerRouter;
    private readonly MusicJobRegistry _jobRegistry;
    private readonly IMusicProgressNotifier _notifier;
    private readonly IMusicLyricsService _lyricsService;
    private readonly IMusicLrcService _lrcService;
    private readonly IMusicSkillService _skillService;
    private readonly INovelService _novelService;
    private readonly MusicOptions _options;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<MusicService> _logger;

    public MusicService(
        IMusicStore store,
        MusicProviderRouter providerRouter,
        MusicJobRegistry jobRegistry,
        IMusicProgressNotifier notifier,
        IMusicLyricsService lyricsService,
        IMusicLrcService lrcService,
        IMusicSkillService skillService,
        INovelService novelService,
        IOptions<MusicOptions> options,
        IWebHostEnvironment environment,
        ILogger<MusicService> logger)
    {
        _store = store;
        _providerRouter = providerRouter;
        _jobRegistry = jobRegistry;
        _notifier = notifier;
        _lyricsService = lyricsService;
        _lrcService = lrcService;
        _skillService = skillService;
        _novelService = novelService;
        _options = options.Value;
        _environment = environment;
        _logger = logger;
    }

    public async Task<MusicProjectDetail> CreateProjectAsync(
        Guid userId,
        CreateMusicProjectRequest request,
        CancellationToken ct)
    {
        var skillId = await _skillService.ResolveProjectSkillIdAsync(userId, request.SkillId, ct);
        var now = DateTime.UtcNow;
        var project = new MusicProjectEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = request.Title.Trim(),
            Genre = request.Genre?.Trim(),
            MoodTags = request.MoodTags?.Trim(),
            Description = request.Description?.Trim(),
            LinkedNovelId = request.LinkedNovelId,
            SkillId = skillId,
            Status = MusicProjectStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now
        };
        await _store.CreateProjectAsync(project);
        EnsureProjectDirectory(project.Id);
        return (await GetProjectAsync(userId, project.Id, ct))!;
    }

    public async Task<IReadOnlyList<MusicProjectSummary>> ListProjectsAsync(
        Guid userId,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        var projects = await _store.ListProjectsAsync(userId, page, pageSize);
        var result = new List<MusicProjectSummary>();
        foreach (var project in projects)
        {
            var tracks = await _store.ListTracksAsync(project.Id);
            var skillName = project.SkillId.HasValue
                ? (await _skillService.GetAsync(userId, project.SkillId.Value, ct))?.Name
                : null;
            result.Add(new MusicProjectSummary(
                project.Id,
                project.Title,
                project.Genre,
                project.MoodTags,
                project.SkillId,
                skillName,
                project.Status,
                tracks.Count,
                tracks.Count(x => x.Status == MusicTrackStatus.Ready),
                project.CreatedAt,
                project.UpdatedAt));
        }

        return result;
    }

    public async Task<MusicProjectDetail?> GetProjectAsync(Guid userId, Guid projectId, CancellationToken ct)
    {
        var project = await _store.FindProjectAsync(userId, projectId);
        if (project is null) return null;
        var tracks = await _store.ListTracksAsync(projectId);
        var skillName = project.SkillId.HasValue
            ? (await _skillService.GetAsync(userId, project.SkillId.Value, ct))?.Name
            : null;
        return new MusicProjectDetail(
            project.Id,
            project.UserId,
            project.Title,
            project.Genre,
            project.MoodTags,
            project.Description,
            project.LinkedNovelId,
            project.SkillId,
            skillName,
            project.Status,
            project.CreatedAt,
            project.UpdatedAt,
            tracks.Select(MapTrackSummary).ToList());
    }

    public async Task<MusicProjectDetail?> UpdateProjectAsync(
        Guid userId,
        Guid projectId,
        UpdateMusicProjectRequest request,
        CancellationToken ct)
    {
        var project = await _store.FindProjectAsync(userId, projectId);
        if (project is null) return null;

        if (!string.IsNullOrWhiteSpace(request.Title)) project.Title = request.Title.Trim();
        if (request.Genre is not null) project.Genre = request.Genre.Trim();
        if (request.MoodTags is not null) project.MoodTags = request.MoodTags.Trim();
        if (request.Description is not null) project.Description = request.Description.Trim();
        if (request.Status.HasValue) project.Status = request.Status.Value;
        if (request.LinkedNovelId.HasValue) project.LinkedNovelId = request.LinkedNovelId;
        if (request.SkillId.HasValue)
        {
            project.SkillId = await _skillService.ResolveProjectSkillIdAsync(userId, request.SkillId, ct);
        }
        project.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateProjectAsync(project);
        return await GetProjectAsync(userId, projectId, ct);
    }

    public Task<bool> DeleteProjectAsync(Guid userId, Guid projectId, CancellationToken ct)
    {
        var dir = GetProjectDirectory(projectId);
        var deleted = _store.DeleteProjectAsync(userId, projectId);
        if (Directory.Exists(dir))
        {
            try { Directory.Delete(dir, true); } catch (Exception ex) { _logger.LogWarning(ex, "Failed to delete music project dir {Dir}", dir); }
        }

        return deleted;
    }

    public async Task<MusicTrackDetail> CreateTrackAsync(
        Guid userId,
        Guid projectId,
        CreateMusicTrackRequest request,
        CancellationToken ct)
    {
        var project = await _store.FindProjectAsync(userId, projectId)
            ?? throw new InvalidOperationException("项目不存在。");
        var tracks = await _store.ListTracksAsync(projectId);
        var now = DateTime.UtcNow;
        var track = new MusicTrackEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            Title = request.Title.Trim(),
            SectionType = request.SectionType?.Trim(),
            Lyrics = request.Lyrics,
            StylePrompt = request.StylePrompt,
            Version = 1,
            SortOrder = tracks.Count,
            Status = MusicTrackStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now
        };
        await _store.CreateTrackAsync(track);
        project.UpdatedAt = now;
        await _store.UpdateProjectAsync(project);
        return (await GetTrackAsync(userId, projectId, track.Id, ct))!;
    }

    public async Task<MusicTrackDetail?> GetTrackAsync(Guid userId, Guid projectId, Guid trackId, CancellationToken ct)
    {
        if (await _store.FindProjectAsync(userId, projectId) is null) return null;
        var track = await _store.FindTrackAsync(projectId, trackId);
        if (track is null) return null;
        var activeJob = await _store.FindActiveJobForTrackAsync(trackId);
        return MapTrackDetail(track, activeJob);
    }

    public async Task<MusicTrackDetail?> UpdateTrackAsync(
        Guid userId,
        Guid projectId,
        Guid trackId,
        UpdateMusicTrackRequest request,
        CancellationToken ct)
    {
        if (await _store.FindProjectAsync(userId, projectId) is null) return null;
        var track = await _store.FindTrackAsync(projectId, trackId);
        if (track is null) return null;

        if (!string.IsNullOrWhiteSpace(request.Title)) track.Title = request.Title.Trim();
        if (request.SectionType is not null) track.SectionType = request.SectionType.Trim();
        if (request.Lyrics is not null) track.Lyrics = request.Lyrics;
        if (request.StylePrompt is not null) track.StylePrompt = request.StylePrompt;
        track.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateTrackAsync(track);
        return await GetTrackAsync(userId, projectId, trackId, ct);
    }

    public async Task<bool> DeleteTrackAsync(Guid userId, Guid projectId, Guid trackId, CancellationToken ct)
    {
        if (await _store.FindProjectAsync(userId, projectId) is null) return false;
        return await _store.DeleteTrackAsync(projectId, trackId);
    }

    public async Task<MusicGenerationJobSummary> StartGenerationAsync(
        Guid userId,
        Guid projectId,
        Guid trackId,
        GenerateMusicTrackRequest request,
        CancellationToken ct)
    {
        var project = await _store.FindProjectAsync(userId, projectId)
            ?? throw new InvalidOperationException("项目不存在。");
        var track = await _store.FindTrackAsync(projectId, trackId)
            ?? throw new InvalidOperationException("曲目不存在。");

        var active = await _store.FindActiveJobForTrackAsync(trackId);
        if (active is not null)
        {
            var staleBefore = DateTime.UtcNow.AddMinutes(-45);
            var lastTouch = active.UpdatedAt ?? active.CreatedAt;
            if (lastTouch < staleBefore)
            {
                active.Status = MusicJobStatus.Failed;
                active.ErrorMessage = "任务超时，已自动释放";
                active.CompletedAt = DateTime.UtcNow;
                active.UpdatedAt = DateTime.UtcNow;
                await _store.UpdateJobAsync(active);
                if (track.Status == MusicTrackStatus.Generating)
                {
                    track.Status = MusicTrackStatus.Draft;
                    track.LastError = active.ErrorMessage;
                    track.UpdatedAt = DateTime.UtcNow;
                    await _store.UpdateTrackAsync(track);
                }
            }
            else
            {
                throw new InvalidOperationException("该曲目已有进行中的生成任务，请等待完成或稍后再试。");
            }
        }

        var resolved = await _providerRouter.ResolveAsync(userId, request.ProviderName, ct);
        var duration = Math.Clamp(request.DurationSeconds ?? 30, 5, _options.MaxDurationSeconds);
        var skillHints = await _skillService.ResolveSunoHintsAsync(userId, project.SkillId, ct);
        var suno = request.Suno ?? new SunoGenerationOptions();
        var stylePrompt = !string.IsNullOrWhiteSpace(suno.StyleTags)
            ? suno.StyleTags.Trim()
            : track.StylePrompt;
        if (string.IsNullOrWhiteSpace(stylePrompt))
        {
            stylePrompt = skillHints.StyleTags;
        }
        if (string.IsNullOrWhiteSpace(stylePrompt))
        {
            stylePrompt = BuildDefaultStyleTags(project);
        }
        track.StylePrompt = stylePrompt;

        var hasLyrics = !string.IsNullOrWhiteSpace(track.Lyrics);
        var instrumental = suno.Instrumental ?? skillHints.Instrumental ?? !hasLyrics;
        var modelName = MusicSunoCompliance.NormalizeModel(
            suno.Model ?? skillHints.Model ?? resolved.ModelName,
            _options.SunoModel);
        var negativeTags = suno.NegativeTags ?? skillHints.NegativeTags;
        var songTitle = suno.SongTitle ?? track.Title;
        var description = suno.Description ?? BuildSunoDescription(project, stylePrompt!);

        var submitPayload = new MusicJobSubmitPayload(
            stylePrompt!,
            track.Lyrics,
            duration,
            songTitle,
            instrumental,
            resolved.ApiBaseUrl,
            modelName,
            negativeTags,
            description);

        var now = DateTime.UtcNow;
        var job = new MusicGenerationJobEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ProjectId = projectId,
            TrackId = trackId,
            ProviderName = resolved.ProviderLabel,
            ExternalJobId = null,
            SubmitPayloadJson = JsonSerializer.Serialize(submitPayload),
            Status = MusicJobStatus.Pending,
            Progress = 0.02,
            CurrentStep = "queued",
            CreatedAt = now,
            UpdatedAt = now
        };
        await _store.CreateJobAsync(job);

        track.Status = MusicTrackStatus.Generating;
        track.LastError = null;
        track.UpdatedAt = now;
        await _store.UpdateTrackAsync(track);

        var summary = MapJobSummary(job);
        await _notifier.NotifyJobStartedAsync(userId, summary, ct);
        return summary;
    }

    public async Task<MusicGenerationJobSummary?> GetJobAsync(Guid userId, Guid jobId, CancellationToken ct)
    {
        var job = await _store.FindJobAsync(userId, jobId);
        return job is null ? null : MapJobSummary(job);
    }

    public async Task ProcessPendingJobsAsync(CancellationToken ct)
    {
        var jobs = await _store.ListPendingJobsAsync(20);
        foreach (var job in jobs)
        {
            if (job.Status is MusicJobStatus.Completed or MusicJobStatus.Failed or MusicJobStatus.Cancelled)
            {
                continue;
            }

            try
            {
                await ProcessSingleJobAsync(job, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Music job {JobId} processing failed", job.Id);
                job.Status = MusicJobStatus.Failed;
                job.ErrorMessage = FormatJobErrorMessage(ex);
                job.UpdatedAt = DateTime.UtcNow;
                job.CompletedAt = DateTime.UtcNow;
                await _store.UpdateJobAsync(job);

                var failedTrack = await _store.FindTrackAsync(job.ProjectId, job.TrackId);
                if (failedTrack is not null)
                {
                    failedTrack.Status = MusicTrackStatus.Failed;
                    failedTrack.LastError = job.ErrorMessage;
                    failedTrack.UpdatedAt = DateTime.UtcNow;
                    await _store.UpdateTrackAsync(failedTrack);
                }

                await _notifier.NotifyJobFailedAsync(job.UserId, job.Id, job.ErrorMessage, ct);
            }
        }
    }

    public async Task<bool> CancelJobAsync(Guid userId, Guid jobId, CancellationToken ct)
    {
        var job = await _store.FindJobAsync(userId, jobId);
        if (job is null) return false;
        if (job.Status is MusicJobStatus.Completed or MusicJobStatus.Failed) return false;

        _jobRegistry.TryCancel(jobId);
        job.Status = MusicJobStatus.Cancelled;
        job.UpdatedAt = DateTime.UtcNow;
        job.CompletedAt = DateTime.UtcNow;
        await _store.UpdateJobAsync(job);

        var track = await _store.FindTrackAsync(job.ProjectId, job.TrackId);
        if (track is not null)
        {
            track.Status = MusicTrackStatus.Draft;
            track.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateTrackAsync(track);
        }

        return true;
    }

    public async Task<(Stream Stream, string ContentType, string FileName)?> OpenAudioAsync(
        Guid userId,
        Guid projectId,
        Guid trackId,
        CancellationToken ct)
    {
        if (await _store.FindProjectAsync(userId, projectId) is null) return null;
        var track = await _store.FindTrackAsync(projectId, trackId);
        if (track is null || string.IsNullOrWhiteSpace(track.AudioPath)) return null;

        var fullPath = ResolveStoragePath(track.AudioPath);
        if (!File.Exists(fullPath)) return null;

        var ext = Path.GetExtension(fullPath).ToLowerInvariant();
        var contentType = ext switch
        {
            ".mp3" => "audio/mpeg",
            ".wav" => "audio/wav",
            _ => "application/octet-stream"
        };
        var stream = File.OpenRead(fullPath);
        return (stream, contentType, Path.GetFileName(fullPath));
    }

    public async Task<MusicTrackDetail?> TrimTrackAsync(
        Guid userId,
        Guid projectId,
        Guid trackId,
        TrimMusicTrackRequest request,
        CancellationToken ct)
    {
        if (await _store.FindProjectAsync(userId, projectId) is null) return null;
        var track = await _store.FindTrackAsync(projectId, trackId);
        if (track is null || string.IsNullOrWhiteSpace(track.AudioPath)) return null;

        var inputPath = ResolveStoragePath(track.AudioPath);
        if (!File.Exists(inputPath)) return null;

        var outputRel = BuildAudioRelativePath(projectId, trackId, track.Version + 1, ".wav");
        var outputPath = ResolveStoragePath(outputRel);
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        await MusicAudioTrimService.TrimAsync(
            inputPath,
            outputPath,
            request.StartSeconds,
            request.EndSeconds,
            request.FadeIn,
            request.FadeOut,
            _logger,
            ct);

        track.Version += 1;
        track.AudioPath = outputRel;
        track.DurationMs = Math.Max(0, (int)((request.EndSeconds - request.StartSeconds) * 1000));
        track.Status = MusicTrackStatus.Ready;
        track.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateTrackAsync(track);

        return await GetTrackAsync(userId, projectId, trackId, ct);
    }

    public async Task<MusicTrackDetail?> GenerateFromNovelChapterAsync(
        Guid userId,
        Guid projectId,
        Guid novelId,
        Guid chapterId,
        CancellationToken ct)
    {
        var project = await _store.FindProjectAsync(userId, projectId)
            ?? throw new InvalidOperationException("项目不存在。");
        var contentItem = await _novelService.GetChapterContentAsync(userId, novelId, chapterId);
        if (string.IsNullOrWhiteSpace(contentItem?.Content))
        {
            throw new InvalidOperationException("章节内容为空。");
        }

        var content = contentItem.Content!;
        var excerpt = content.Length > 800 ? content[..800] : content;
        var skillContent = await _skillService.ResolveSkillContentAsync(userId, project.SkillId, ct);
        var stylePrompt = await _lyricsService.GenerateStylePromptAsync(
            userId,
            project.Title,
            $"chapter atmosphere: {excerpt}",
            project.Genre,
            skillContent,
            ct);

        var track = await CreateTrackAsync(userId, projectId, new CreateMusicTrackRequest(
            $"BGM-{chapterId.ToString()[..8]}",
            "bgm",
            null,
            stylePrompt), ct);

        project.LinkedNovelId = novelId;
        project.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateProjectAsync(project);
        return track;
    }

    public async Task<MusicSunoDefaultsResponse> GetSunoDefaultsAsync(
        Guid userId,
        Guid projectId,
        Guid trackId,
        CancellationToken ct)
    {
        var project = await _store.FindProjectAsync(userId, projectId)
            ?? throw new InvalidOperationException("项目不存在。");
        var track = await _store.FindTrackAsync(projectId, trackId)
            ?? throw new InvalidOperationException("曲目不存在。");

        var skillName = project.SkillId.HasValue
            ? (await _skillService.GetAsync(userId, project.SkillId.Value, ct))?.Name
            : null;
        var hints = await _skillService.ResolveSunoHintsAsync(userId, project.SkillId, ct);
        var hasLyrics = !string.IsNullOrWhiteSpace(track.Lyrics);
        var styleTags = track.StylePrompt ?? hints.StyleTags ?? project.Genre ?? "pop, melodic";
        var defaults = new SunoGenerationOptions(
            Model: MusicSunoCompliance.NormalizeModel(hints.Model, _options.SunoModel),
            Instrumental: hints.Instrumental ?? !hasLyrics,
            StyleTags: styleTags,
            NegativeTags: hints.NegativeTags ?? "noise, low quality",
            SongTitle: track.Title,
            Description: BuildSunoDescription(project, styleTags));

        return new MusicSunoDefaultsResponse(defaults, skillName, hasLyrics);
    }

    public async Task<IReadOnlyList<MusicProviderItem>> ListProvidersAsync(Guid userId, CancellationToken ct)
    {
        var items = await _store.ListProvidersAsync(userId);
        return items.Select(MapProviderItem).ToList();
    }

    public async Task<MusicProviderItem> UpsertProviderAsync(
        Guid userId,
        Guid? providerId,
        UpsertMusicProviderRequest request,
        CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var entity = providerId.HasValue
            ? await _store.FindProviderAsync(userId, providerId.Value)
            : null;
        entity ??= new MusicProviderEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CreatedAt = now
        };

        entity.ProviderName = request.ProviderName.Trim();
        entity.ApiBaseUrl = request.ApiBaseUrl.Trim();
        if (!string.IsNullOrWhiteSpace(request.ApiKey))
        {
            entity.ApiKey = request.ApiKey.Trim();
        }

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

    private async Task ProcessSingleJobAsync(MusicGenerationJobEntity job, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(job.ExternalJobId))
        {
            await SubmitQueuedJobAsync(job, ct);
            if (string.IsNullOrWhiteSpace(job.ExternalJobId))
            {
                return;
            }
        }

        var resolved = await _providerRouter.ResolveAsync(job.UserId, job.ProviderName, ct);
        var status = await resolved.Provider.PollAsync(job.ExternalJobId, resolved.ApiKey, ct);

        job.Progress = status.Progress;
        job.CurrentStep = status.CurrentStep;
        job.UpdatedAt = DateTime.UtcNow;

        if (!status.IsCompleted && !status.IsFailed)
        {
            await _store.UpdateJobAsync(job);
            await _notifier.NotifyJobProgressAsync(job.UserId, job.Id, job.Progress, job.CurrentStep, ct);
            return;
        }

        if (status.IsFailed)
        {
            job.Status = MusicJobStatus.Failed;
            job.ErrorMessage = status.ErrorMessage ?? "生成失败";
            job.CompletedAt = DateTime.UtcNow;
            await _store.UpdateJobAsync(job);

            var failedTrack = await _store.FindTrackAsync(job.ProjectId, job.TrackId);
            if (failedTrack is not null)
            {
                failedTrack.Status = MusicTrackStatus.Failed;
                failedTrack.LastError = job.ErrorMessage;
                failedTrack.UpdatedAt = DateTime.UtcNow;
                await _store.UpdateTrackAsync(failedTrack);
            }

            await _notifier.NotifyJobFailedAsync(job.UserId, job.Id, job.ErrorMessage, ct);
            return;
        }

        var track = await _store.FindTrackAsync(job.ProjectId, job.TrackId)
            ?? throw new InvalidOperationException("曲目不存在。");
        var ext = resolved.Provider.ProviderName is "Replicate" or "Suno" ? ".mp3" : ".wav";
        var relativePath = BuildAudioRelativePath(job.ProjectId, job.TrackId, track.Version, ext);
        var fullPath = ResolveStoragePath(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using (var audioStream = await resolved.Provider.DownloadAudioAsync(
            job.ExternalJobId, status.OutputUrl, resolved.ApiKey, ct))
        await using (var fileStream = File.Create(fullPath))
        {
            await audioStream.CopyToAsync(fileStream, ct);
        }

        track.AudioPath = relativePath;
        track.Status = MusicTrackStatus.Ready;
        track.LastError = null;
        track.DurationMs = Math.Max(track.DurationMs, 30000);
        track.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateTrackAsync(track);

        if (resolved.Provider.ProviderName == "Suno"
            && !string.IsNullOrWhiteSpace(job.ExternalJobId)
            && !LrcTextHelper.HasLrcTimestamps(track.Lyrics))
        {
            try
            {
                await _lrcService.TryApplySunoTimelineAsync(
                    job.UserId,
                    job.ProjectId,
                    job.TrackId,
                    job.ExternalJobId,
                    resolved.ApiKey,
                    ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Auto Suno LRC failed for track {TrackId}", job.TrackId);
            }
        }

        job.Status = MusicJobStatus.Completed;
        job.Progress = 1;
        job.CurrentStep = "completed";
        job.CompletedAt = DateTime.UtcNow;
        await _store.UpdateJobAsync(job);

        var audioUrl = $"/api/music/projects/{job.ProjectId}/tracks/{job.TrackId}/audio";
        await _notifier.NotifyJobCompletedAsync(job.UserId, job.Id, job.TrackId, audioUrl, ct);
    }

    private async Task SubmitQueuedJobAsync(MusicGenerationJobEntity job, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(job.SubmitPayloadJson))
        {
            throw new InvalidOperationException("任务缺少提交参数。");
        }

        var payload = JsonSerializer.Deserialize<MusicJobSubmitPayload>(job.SubmitPayloadJson)
            ?? throw new InvalidOperationException("任务提交参数无效。");

        var resolved = await _providerRouter.ResolveAsync(job.UserId, job.ProviderName, ct);
        const int maxAttempts = 2;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            job.CurrentStep = attempt == 1 ? "submitting" : "rewriting_lyrics";
            job.Progress = attempt == 1 ? 0.05 : 0.06;
            job.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateJobAsync(job);
            await _notifier.NotifyJobProgressAsync(job.UserId, job.Id, job.Progress, job.CurrentStep, ct);

            try
            {
                var handle = await resolved.Provider.SubmitAsync(
                    new MusicGenerationRequest(
                        payload.StylePrompt,
                        payload.Lyrics,
                        payload.DurationSeconds,
                        payload.SongTitle,
                        payload.Instrumental,
                        payload.ApiBaseUrl,
                        payload.ModelName,
                        payload.NegativeTags,
                        payload.DescriptionOverride),
                    resolved.ApiKey,
                    ct);

                job.ExternalJobId = handle.ExternalJobId;
                job.Status = MusicJobStatus.Running;
                job.Progress = 0.08;
                job.CurrentStep = "submitted";
                job.SubmitPayloadJson = JsonSerializer.Serialize(payload);
                job.UpdatedAt = DateTime.UtcNow;
                await _store.UpdateJobAsync(job);
                await _notifier.NotifyJobProgressAsync(job.UserId, job.Id, job.Progress, job.CurrentStep, ct);
                return;
            }
            catch (InvalidOperationException ex) when (
                attempt < maxAttempts
                && !string.IsNullOrWhiteSpace(payload.Lyrics)
                && !payload.Instrumental
                && MusicSunoCompliance.IsCopyrightRejection(ex.Message))
            {
                _logger.LogInformation("Suno rejected lyrics for job {JobId}, rewriting and retrying", job.Id);
                var rewritten = await _lyricsService.RewriteForSunoComplianceAsync(job.UserId, payload.Lyrics, ct);
                payload = payload with { Lyrics = rewritten };
                job.SubmitPayloadJson = JsonSerializer.Serialize(payload);

                var track = await _store.FindTrackAsync(job.ProjectId, job.TrackId);
                if (track is not null)
                {
                    track.Lyrics = rewritten;
                    track.UpdatedAt = DateTime.UtcNow;
                    await _store.UpdateTrackAsync(track);
                }
            }
            catch (InvalidOperationException)
            {
                throw;
            }
        }
    }

    private MusicTrackSummary MapTrackSummary(MusicTrackEntity track) =>
        new(track.Id, track.ProjectId, track.Title, track.SectionType, track.Version, track.Status,
            track.DurationMs, !string.IsNullOrWhiteSpace(track.AudioPath), track.CreatedAt, track.UpdatedAt);

    private MusicTrackDetail MapTrackDetail(MusicTrackEntity track, MusicGenerationJobEntity? job) =>
        new(track.Id, track.ProjectId, track.Title, track.SectionType, track.Lyrics, track.StylePrompt,
            track.Version, track.Status, track.DurationMs,
            string.IsNullOrWhiteSpace(track.AudioPath)
                ? null
                : $"/api/music/projects/{track.ProjectId}/tracks/{track.Id}/audio",
            track.LastError,
            job is null ? null : MapJobSummary(job),
            track.CreatedAt, track.UpdatedAt);

    private static MusicGenerationJobSummary MapJobSummary(MusicGenerationJobEntity job) =>
        new(job.Id, job.TrackId, job.ProviderName, job.Status, job.Progress, job.CurrentStep,
            job.ErrorMessage, job.CreatedAt, job.CompletedAt);

    private static MusicProviderItem MapProviderItem(MusicProviderEntity entity) =>
        new(entity.Id, entity.ProviderName, entity.ApiBaseUrl, entity.ModelName,
            MaskApiKey(entity.ApiKey), entity.IsEnabled, entity.Priority, entity.TimeoutSeconds, entity.CreatedAt);

    private static string? MaskApiKey(string? apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || apiKey.Length <= 8) return apiKey;
        return apiKey[..4] + "****" + apiKey[^4..];
    }

    private static string BuildSunoDescription(MusicProjectEntity project, string stylePrompt)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(project.Description)) parts.Add(project.Description.Trim());
        if (!string.IsNullOrWhiteSpace(stylePrompt)) parts.Add(stylePrompt.Trim());
        if (!string.IsNullOrWhiteSpace(project.MoodTags)) parts.Add($"mood: {project.MoodTags.Trim()}");
        return parts.Count > 0 ? string.Join(". ", parts) : project.Title;
    }

    private static string BuildDefaultStyleTags(MusicProjectEntity project)
    {
        var tags = new List<string>();
        if (!string.IsNullOrWhiteSpace(project.Genre)) tags.Add(project.Genre.Trim());
        if (!string.IsNullOrWhiteSpace(project.MoodTags))
        {
            tags.AddRange(project.MoodTags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        return tags.Count > 0 ? string.Join(", ", tags) : "pop, melodic, emotional";
    }

    private static string FormatJobErrorMessage(Exception ex)
    {
        if (ex is TaskCanceledException or TimeoutException)
        {
            return "Suno 接口响应超时，请检查网络或 API Key 后重试。";
        }

        return MusicSunoCompliance.TranslateError(ex.Message);
    }

    private void EnsureProjectDirectory(Guid projectId)
    {
        Directory.CreateDirectory(GetProjectDirectory(projectId));
    }

    private string GetProjectDirectory(Guid projectId) =>
        Path.Combine(ResolveStorageRoot(), projectId.ToString());

    private string ResolveStorageRoot()
    {
        if (Path.IsPathRooted(_options.StorageRoot)) return _options.StorageRoot;
        return Path.GetFullPath(Path.Combine(_environment.ContentRootPath, _options.StorageRoot));
    }

    private string ResolveStoragePath(string relativePath)
    {
        if (Path.IsPathRooted(relativePath)) return relativePath;
        return Path.GetFullPath(Path.Combine(ResolveStorageRoot(), relativePath));
    }

    private static string BuildAudioRelativePath(Guid projectId, Guid trackId, int version, string ext) =>
        Path.Combine(projectId.ToString(), trackId.ToString(), $"v{version}{ext}");
}
