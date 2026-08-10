using System.Security.Claims;
using System.Text.Json;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CyberTranslator.Api.Hubs;

[Authorize]
public sealed class NovelHub : Hub
{
    private readonly INovelService _novelService;
    private readonly INovelJobService _jobService;
    private readonly NovelJobRegistry _jobRegistry;
    private readonly IHubUserContext _hubUserContext;

    public NovelHub(
        INovelService novelService,
        INovelJobService jobService,
        NovelJobRegistry jobRegistry,
        IHubUserContext hubUserContext)
    {
        _novelService = novelService;
        _jobService = jobService;
        _jobRegistry = jobRegistry;
        _hubUserContext = hubUserContext;
    }

    /// <summary>
    /// 流式生成单章内容。客户端监听：
    ///   "JobStarted" — { jobId, jobType, novelId, chapterId }
    ///   "AiStreamChunk" — { jobId, operation, text, done }
    ///   "ContentChunk" — { chapterId, text, done }
    ///   "ContentCompleted" / "ContentFailed"
    /// </summary>
    public async Task GenerateChapterContent(Guid novelId, Guid chapterId, Guid? resumeJobId = null)
    {
        var userId = BindHubUser();
        if (userId == Guid.Empty)
        {
            await Clients.Caller.SendAsync("ContentFailed", new { chapterId = chapterId.ToString(), message = "未识别到登录用户，请重新登录。" });
            return;
        }

        var job = resumeJobId.HasValue
            ? await _jobService.GetJobAsync(userId, resumeJobId.Value)
            : await _jobService.CreateJobAsync(userId, novelId, "chapter_content", chapterId);

        if (job is null)
        {
            await Clients.Caller.SendAsync("ContentFailed", new { chapterId = chapterId.ToString(), message = "任务不存在。" });
            return;
        }

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(Context.ConnectionAborted);
        _jobRegistry.Register(job.Id, linkedCts);

        try
        {
            await EmitJobStarted(job);
            await Clients.Caller.SendAsync("ContentStarted", new { chapterId = chapterId.ToString(), jobId = job.Id.ToString() });

            var project = await _novelService.GetProjectAsync(userId, novelId);
            if (project?.FictionFormat == 1)
            {
                var interactionHeader = await _novelService.BuildShortStoryInteractionHeaderAsync(
                    userId, novelId, chapterId, linkedCts.Token);
                await EmitStreamChunk(job.Id, "prompt", interactionHeader, false);
            }

            await foreach (var chunk in _novelService.StreamChapterContentAsync(
                userId, novelId, chapterId, linkedCts.Token, job.Id))
            {
                await EmitStreamChunk(job.Id, "chapter_content", chunk, false);
                await Clients.Caller.SendAsync("ContentChunk", new
                {
                    chapterId = chapterId.ToString(),
                    jobId = job.Id.ToString(),
                    text = chunk,
                    done = false
                }, linkedCts.Token);
            }

            await EmitStreamChunk(job.Id, "chapter_content", string.Empty, true);
            await Clients.Caller.SendAsync("ContentCompleted", new
            {
                chapterId = chapterId.ToString(),
                jobId = job.Id.ToString(),
                at = DateTimeOffset.UtcNow
            });
        }
        catch (OperationCanceledException) when (linkedCts.Token.IsCancellationRequested)
        {
            await _jobService.MarkPausedAsync(userId, job.Id, "用户中断或连接断开");
            await Clients.Caller.SendAsync("JobPaused", new JobControlResult(job.Id, 2, "任务已暂停，可稍后继续。"));
        }
        catch (OperationCanceledException ex)
        {
            var message = FormatRemoteTimeoutMessage(ex)
                ?? "模型响应超时。请在 系统 → AI 模型配置 → 写作 中将超时设为 600 秒以上后重试。";
            await SafeMarkFailedAsync(userId, job.Id, message);
            await Clients.Caller.SendAsync("ContentFailed", new { chapterId = chapterId.ToString(), message });
        }
        catch (Exception ex)
        {
            var message = FormatHubErrorMessage(ex);
            await SafeMarkFailedAsync(userId, job.Id, message);
            await Clients.Caller.SendAsync("ContentFailed", new { chapterId = chapterId.ToString(), message });
        }
        finally
        {
            _jobRegistry.Unregister(job.Id);
        }
    }

    public async Task ParseReferenceNovel(Guid referenceId, Guid? resumeJobId = null)
    {
        var userId = GetUserId();
        var job = resumeJobId.HasValue
            ? await _jobService.GetJobAsync(userId, resumeJobId.Value)
            : await _jobService.CreateJobAsync(userId, referenceId, "reference_parse");

        if (job is null)
        {
            await Clients.Caller.SendAsync("AnalysisFailed", new { message = "任务不存在。" });
            return;
        }

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(Context.ConnectionAborted);
        _jobRegistry.Register(job.Id, linkedCts);

        try
        {
            await EmitJobStarted(job);

            await foreach (var progress in _novelService.StreamParseReferenceLibraryAsync(
                userId, referenceId, linkedCts.Token, job.Id))
            {
                if (progress.Step == "ai_stream")
                {
                    await EmitStreamChunk(job.Id, progress.AiOperation ?? "reference_parse", progress.Text, false);
                    continue;
                }

                await Clients.Caller.SendAsync("AnalysisStep", new
                {
                    jobId = job.Id.ToString(),
                    step = progress.Step,
                    text = progress.Text,
                    done = progress.Step == "complete"
                }, linkedCts.Token);
            }

            await EmitStreamChunk(job.Id, "reference_parse", string.Empty, true);

            await Clients.Caller.SendAsync("AnalysisCompleted", new
            {
                novelId = referenceId.ToString(),
                jobId = job.Id.ToString(),
                isReference = true
            });
        }
        catch (OperationCanceledException)
        {
            await _jobService.MarkPausedAsync(userId, job.Id, "用户中断或连接断开");
            await Clients.Caller.SendAsync("JobPaused", new JobControlResult(job.Id, 2, "参考库解析已暂停，可稍后继续。"));
        }
        catch (Exception ex)
        {
            await _jobService.MarkFailedAsync(userId, job.Id, ex.Message);
            await Clients.Caller.SendAsync("AnalysisFailed", new { message = ex.Message, jobId = job.Id.ToString() });
        }
        finally
        {
            _jobRegistry.Unregister(job.Id);
        }
    }

    public async Task GenerateCreativeFramework(Guid novelId, string creativeBrief, int chapterCount, int wordCountPerChapter, Guid? resumeJobId = null)
    {
        var userId = BindHubUser();
        if (userId == Guid.Empty)
        {
            await Clients.Caller.SendAsync("WorkflowFailed", new { step = "framework", message = "未识别到登录用户，请重新登录。" });
            return;
        }

        NovelJobItem? job = null;
        try
        {
            job = resumeJobId.HasValue
                ? await _jobService.GetJobAsync(userId, resumeJobId.Value)
                : await _jobService.CreateJobAsync(userId, novelId, "creative_framework");

            if (job is null)
            {
                await Clients.Caller.SendAsync("WorkflowFailed", new { step = "framework", message = "任务不存在。" });
                return;
            }

            if (!resumeJobId.HasValue)
            {
                await _jobService.UpdateCheckpointAsync(
                    userId,
                    job.Id,
                    JsonSerializer.Serialize(new ResumeFrameworkCheckpoint(creativeBrief, chapterCount, wordCountPerChapter)));
            }

            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(Context.ConnectionAborted);
            _jobRegistry.Register(job.Id, linkedCts);

            try
            {
                await EmitJobStarted(job);
                var request = new CreativeFrameworkRequest(creativeBrief, chapterCount, wordCountPerChapter);

                await foreach (var chunk in _novelService.StreamCreativeFrameworkAsync(
                                   userId, novelId, request, linkedCts.Token, job.Id))
                {
                    await EmitStreamChunk(job.Id, "creative_framework", chunk, false);
                }

                await EmitStreamChunk(job.Id, "creative_framework", string.Empty, true);
                var detail = await _novelService.GetProjectAsync(userId, novelId);
                await Clients.Caller.SendAsync("FrameworkCompleted", new { novelId = novelId.ToString(), jobId = job.Id.ToString(), status = detail?.Status });
            }
            catch (OperationCanceledException)
            {
                await _jobService.MarkPausedAsync(userId, job.Id, "用户中断");
                await Clients.Caller.SendAsync("JobPaused", new JobControlResult(job.Id, 2, "创意框架生成已暂停。"));
            }
            catch (Exception ex)
            {
                await SafeMarkFailedAsync(userId, job.Id, ex.Message);
                await Clients.Caller.SendAsync("WorkflowFailed", new { step = "framework", message = ex.Message });
            }
            finally
            {
                _jobRegistry.Unregister(job.Id);
            }
        }
        catch (Exception ex)
        {
            if (job is not null)
            {
                await SafeMarkFailedAsync(userId, job.Id, ex.Message);
            }

            await Clients.Caller.SendAsync("WorkflowFailed", new { step = "framework", message = ex.Message });
        }
    }

    public async Task GenerateCharacters(Guid novelId, Guid? resumeJobId = null)
    {
        var userId = BindHubUser();
        var job = resumeJobId.HasValue
            ? await _jobService.GetJobAsync(userId, resumeJobId.Value)
            : await _jobService.CreateJobAsync(userId, novelId, "generate_characters");

        if (job is null)
        {
            await Clients.Caller.SendAsync("WorkflowFailed", new { step = "characters", message = "任务不存在。" });
            return;
        }

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(Context.ConnectionAborted);
        _jobRegistry.Register(job.Id, linkedCts);

        try
        {
            await EmitJobStarted(job);

            await foreach (var chunk in _novelService.StreamGenerateCharactersAsync(
                userId, novelId, linkedCts.Token, job.Id))
            {
                await EmitStreamChunk(job.Id, "generate_characters", chunk, false);
            }

            await EmitStreamChunk(job.Id, "generate_characters", string.Empty, true);
            var characters = await _novelService.GetCharactersAsync(userId, novelId);
            await Clients.Caller.SendAsync("CharactersCompleted", new { novelId = novelId.ToString(), jobId = job.Id.ToString(), count = characters.Count });
        }
        catch (OperationCanceledException)
        {
            await _jobService.MarkPausedAsync(userId, job.Id, "用户中断");
            await Clients.Caller.SendAsync("JobPaused", new JobControlResult(job.Id, 2, "角色生成已暂停。"));
        }
        catch (Exception ex)
        {
            await SafeMarkFailedAsync(userId, job.Id, ex.Message);
            await Clients.Caller.SendAsync("WorkflowFailed", new { step = "characters", message = ex.Message });
        }
        finally
        {
            _jobRegistry.Unregister(job.Id);
        }
    }

    public async Task GenerateVolumeChapters(Guid novelId, Guid volumeId, int wordCountPerChapter, Guid? resumeJobId = null)
    {
        var userId = BindHubUser();
        var job = resumeJobId.HasValue
            ? await _jobService.GetJobAsync(userId, resumeJobId.Value)
            : await _jobService.CreateJobAsync(userId, novelId, "volume_chapters", volumeId: volumeId);

        if (job is null)
        {
            await Clients.Caller.SendAsync("WorkflowFailed", new { step = "volume_chapters", message = "任务不存在。" });
            return;
        }

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(Context.ConnectionAborted);
        _jobRegistry.Register(job.Id, linkedCts);

        try
        {
            await EmitJobStarted(job);
            var totalSaved = 0;

            await foreach (var update in _novelService.StreamGenerateVolumeChaptersAsync(
                               userId, novelId, volumeId, wordCountPerChapter, linkedCts.Token, job.Id))
            {
                if (!string.IsNullOrWhiteSpace(update.ProgressMessage))
                {
                    await EmitStreamChunk(job.Id, "volume_chapters", update.ProgressMessage + "\n", false);
                }

                if (!string.IsNullOrWhiteSpace(update.TextChunk))
                {
                    await EmitStreamChunk(job.Id, "volume_chapters", update.TextChunk, false);
                }

                if (update.SavedChapters is { Count: > 0 } saved)
                {
                    totalSaved += saved.Count;
                    await Clients.Caller.SendAsync("VolumeChaptersBatchCompleted", new
                    {
                        novelId = novelId.ToString(),
                        volumeId = volumeId.ToString(),
                        jobId = job.Id.ToString(),
                        chapters = saved
                    }, linkedCts.Token);
                }
            }

            await EmitStreamChunk(job.Id, "volume_chapters", string.Empty, true);
            await Clients.Caller.SendAsync("VolumeChaptersCompleted", new
            {
                novelId = novelId.ToString(),
                volumeId = volumeId.ToString(),
                jobId = job.Id.ToString(),
                added = totalSaved
            });
        }
        catch (OperationCanceledException)
        {
            await _jobService.MarkPausedAsync(userId, job.Id, "用户中断");
            await Clients.Caller.SendAsync("JobPaused", new JobControlResult(job.Id, 2, "章节目录生成已暂停。"));
        }
        catch (Exception ex)
        {
            await SafeMarkFailedAsync(userId, job.Id, ex.Message);
            await Clients.Caller.SendAsync("WorkflowFailed", new { step = "volume_chapters", message = ex.Message });
        }
        finally
        {
            _jobRegistry.Unregister(job.Id);
        }
    }

    public async Task CheckAndPolishChapter(Guid novelId, Guid chapterId, int minWordCount, string? polishInstruction, Guid? resumeJobId = null)
    {
        var userId = GetUserId();
        var job = resumeJobId.HasValue
            ? await _jobService.GetJobAsync(userId, resumeJobId.Value)
            : await _jobService.CreateJobAsync(userId, novelId, "polish", chapterId);

        if (job is null)
        {
            await Clients.Caller.SendAsync("WorkflowFailed", new { step = "polish", message = "任务不存在。" });
            return;
        }

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(Context.ConnectionAborted);
        _jobRegistry.Register(job.Id, linkedCts);

        try
        {
            await EmitJobStarted(job);

            await foreach (var chunk in _novelService.StreamCheckChapterConsistencyAsync(
                userId, novelId, chapterId, linkedCts.Token, job.Id))
            {
                await EmitStreamChunk(job.Id, "consistency", chunk, false);
            }

            await EmitStreamChunk(job.Id, "consistency", string.Empty, true);

            var consistency = await _novelService.GetChapterConsistencyResultAsync(
                userId, novelId, chapterId, linkedCts.Token);
            await Clients.Caller.SendAsync("ConsistencyCompleted", consistency);

            await foreach (var chunk in _novelService.StreamPolishChapterAsync(
                userId, novelId, chapterId, new PolishChapterRequest(minWordCount, polishInstruction), linkedCts.Token, job.Id))
            {
                await EmitStreamChunk(job.Id, "polish", chunk, false);
            }

            await EmitStreamChunk(job.Id, "polish", string.Empty, true);
            var content = await _novelService.GetChapterContentAsync(userId, novelId, chapterId);
            await _jobService.MarkCompletedAsync(userId, job.Id, CancellationToken.None);
            await Clients.Caller.SendAsync("PolishCompleted", new { chapterId = chapterId.ToString(), content = content?.Content });
        }
        catch (OperationCanceledException)
        {
            await _jobService.MarkPausedAsync(userId, job.Id, "用户中断");
            await Clients.Caller.SendAsync("JobPaused", new JobControlResult(job.Id, 2, "润色任务已暂停。"));
        }
        catch (Exception ex)
        {
            await _jobService.MarkFailedAsync(userId, job.Id, ex.Message);
            await Clients.Caller.SendAsync("WorkflowFailed", new { step = "polish", message = ex.Message });
        }
        finally
        {
            _jobRegistry.Unregister(job.Id);
        }
    }

    /// <summary>暂停正在运行的任务</summary>
    public async Task PauseJob(Guid jobId)
    {
        var userId = GetUserId();
        var job = await _jobService.GetJobAsync(userId, jobId);
        if (job is null)
        {
            await Clients.Caller.SendAsync("JobControlFailed", new { jobId = jobId.ToString(), message = "任务不存在。" });
            return;
        }

        if (_jobRegistry.TryCancel(jobId))
        {
            await Clients.Caller.SendAsync("JobPaused", new JobControlResult(jobId, 2, "暂停信号已发送。"));
        }
        else
        {
            await _jobService.MarkPausedAsync(userId, jobId, "手动暂停");
            await Clients.Caller.SendAsync("JobPaused", new JobControlResult(jobId, 2, "任务已标记为暂停。"));
        }
    }

    /// <summary>取消任务</summary>
    public async Task CancelJob(Guid jobId)
    {
        var userId = GetUserId();
        _jobRegistry.TryCancel(jobId);
        await _jobService.MarkCancelledAsync(userId, jobId);
        await Clients.Caller.SendAsync("JobCancelled", new JobControlResult(jobId, 5, "任务已取消。"));
    }

    /// <summary>续跑已暂停的任务（根据 jobType 分发）</summary>
    public async Task ResumeJob(Guid jobId)
    {
        var userId = GetUserId();
        var job = await _jobService.GetJobAsync(userId, jobId);
        if (job is null || job.Status is not (2 or 4))
        {
            await Clients.Caller.SendAsync("JobControlFailed", new { jobId = jobId.ToString(), message = "任务不可续跑。" });
            return;
        }

        await _jobService.MarkRunningAsync(userId, jobId);

        switch (job.JobType)
        {
            case "chapter_content" when job.ChapterId.HasValue:
                await GenerateChapterContent(job.NovelId, job.ChapterId.Value, jobId);
                break;
            case "reference_parse":
                await ParseReferenceNovel(job.NovelId, jobId);
                break;
            case "creative_framework":
                var cp = string.IsNullOrWhiteSpace(job.CheckpointJson)
                    ? null
                    : JsonSerializer.Deserialize<ResumeFrameworkCheckpoint>(job.CheckpointJson);
                await GenerateCreativeFramework(
                    job.NovelId,
                    cp?.CreativeBrief ?? string.Empty,
                    cp?.ChapterCount ?? 20,
                    cp?.WordCountPerChapter ?? 3000,
                    jobId);
                break;
            case "generate_characters":
                await GenerateCharacters(job.NovelId, jobId);
                break;
            case "polish" when job.ChapterId.HasValue:
                var polishCp = string.IsNullOrWhiteSpace(job.CheckpointJson)
                    ? null
                    : JsonSerializer.Deserialize<ResumePolishCheckpoint>(job.CheckpointJson);
                await CheckAndPolishChapter(
                    job.NovelId,
                    job.ChapterId.Value,
                    polishCp?.MinWordCount ?? 3000,
                    polishCp?.PolishInstruction,
                    jobId);
                break;
            default:
                await Clients.Caller.SendAsync("JobControlFailed", new { jobId = jobId.ToString(), message = $"不支持续跑的任务类型：{job.JobType}" });
                break;
        }
    }

    public async Task AnalyzeNovel(Guid novelId)
    {
        var userId = GetUserId();
        try
        {
            await foreach (var progress in _novelService.StreamParseReferenceAsync(userId, novelId, Context.ConnectionAborted))
            {
                await Clients.Caller.SendAsync("AnalysisStep", new
                {
                    step = progress.Step,
                    text = progress.Text,
                    done = false
                }, Context.ConnectionAborted);
            }

            await Clients.Caller.SendAsync("AnalysisCompleted", new { novelId = novelId.ToString() });
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("AnalysisFailed", new { message = ex.Message });
        }
    }

    public async Task CreateFromReferenceHub(CreateFromReferenceRequest request)
    {
        var userId = GetUserId();
        try
        {
            var result = await _novelService.CreateFromReferenceAsync(userId, request, Context.ConnectionAborted);
            await Clients.Caller.SendAsync("FrameworkCompleted", result, CancellationToken.None);
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("WorkflowFailed", new { step = "framework", message = ex.Message });
        }
    }

    /// <summary>
    /// 逐章流式一致性检查。客户端监听：
    ///   "ConsistencyCheckStarted" / "ConsistencyCheckProgress"
    ///   "AiStreamChunk" — operation=consistency
    ///   "ConsistencyChapterCompleted" / "ConsistencyCheckCompleted" / "ConsistencyCheckFailed"
    /// </summary>
    public async Task CheckConsistencyChapters(Guid novelId, Guid sessionId, Guid[] chapterIds)
    {
        var userId = BindHubUser();
        if (userId == Guid.Empty)
        {
            await Clients.Caller.SendAsync("ConsistencyCheckFailed", new
            {
                sessionId = sessionId.ToString(),
                message = "未识别到登录用户，请重新登录。"
            });
            return;
        }

        if (chapterIds is null || chapterIds.Length == 0)
        {
            await Clients.Caller.SendAsync("ConsistencyCheckFailed", new
            {
                sessionId = sessionId.ToString(),
                message = "请至少选择一章。"
            });
            return;
        }

        try
        {
            var chapters = (await _novelService.GetChaptersAsync(userId, novelId))
                .Where(c => chapterIds.Contains(c.Id))
                .OrderBy(c => c.ChapterNumber)
                .ToList();

            if (chapters.Count == 0)
                throw new InvalidOperationException("未选择有效章节。");

            if (chapters.Any(c => c.Status < 1))
                throw new InvalidOperationException("仅可检查已生成正文的章节。");

            await Clients.Caller.SendAsync("ConsistencyCheckStarted", new
            {
                sessionId = sessionId.ToString(),
                novelId = novelId.ToString(),
                totalChapters = chapters.Count
            }, Context.ConnectionAborted);

            var results = new List<ChapterConsistencyChapterResult>();
            for (var i = 0; i < chapters.Count; i++)
            {
                Context.ConnectionAborted.ThrowIfCancellationRequested();
                var chapter = chapters[i];

                await Clients.Caller.SendAsync("ConsistencyCheckProgress", new
                {
                    sessionId = sessionId.ToString(),
                    currentIndex = i + 1,
                    totalChapters = chapters.Count,
                    chapterNumber = chapter.ChapterNumber,
                    chapterTitle = chapter.Title,
                    phase = "一致性检查"
                }, Context.ConnectionAborted);

                await foreach (var chunk in _novelService.StreamCheckChapterConsistencyAsync(
                    userId, novelId, chapter.Id, Context.ConnectionAborted))
                {
                    await EmitStreamChunk(sessionId, "consistency", chunk, false);
                }

                await EmitStreamChunk(sessionId, "consistency", string.Empty, true);

                var result = await _novelService.GetChapterConsistencyResultAsync(
                    userId, novelId, chapter.Id, Context.ConnectionAborted);
                var item = new ChapterConsistencyChapterResult(chapter.Id, chapter.ChapterNumber, chapter.Title, result);
                results.Add(item);

                await Clients.Caller.SendAsync("ConsistencyChapterCompleted", new
                {
                    sessionId = sessionId.ToString(),
                    chapterId = chapter.Id.ToString(),
                    chapterNumber = chapter.ChapterNumber,
                    result
                }, Context.ConnectionAborted);
            }

            await Clients.Caller.SendAsync("ConsistencyCheckCompleted", new
            {
                sessionId = sessionId.ToString(),
                chapters = results
            }, Context.ConnectionAborted);
        }
        catch (OperationCanceledException) when (Context.ConnectionAborted.IsCancellationRequested)
        {
            await Clients.Caller.SendAsync("ConsistencyCheckFailed", new
            {
                sessionId = sessionId.ToString(),
                message = "一致性检查已取消。"
            });
        }
        catch (OperationCanceledException ex)
        {
            var message = FormatRemoteTimeoutMessage(ex)
                ?? "模型响应超时。请在 系统 → AI 模型配置 → 写作 中将超时设为 600 秒以上后重试。";
            await Clients.Caller.SendAsync("ConsistencyCheckFailed", new
            {
                sessionId = sessionId.ToString(),
                message
            });
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("ConsistencyCheckFailed", new
            {
                sessionId = sessionId.ToString(),
                message = FormatHubErrorMessage(ex)
            });
        }
    }

    /// <summary>
    /// 逐章校验敏感词。客户端监听：
    ///   "SensitiveCheckStarted" — { sessionId, novelId, totalChapters }
    ///   "SensitiveCheckProgress" — { sessionId, currentIndex?, totalChapters?, chapterNumber, phase }
    ///   "AiStreamChunk" — { jobId=sessionId, operation, text, done }
    ///   "SensitiveChapterCompleted" — { sessionId, chapter }
    ///   "SensitiveCheckCompleted" / "SensitiveCheckFailed"
    /// </summary>
    public async Task CheckSensitiveWordsChapters(
        Guid novelId,
        Guid sessionId,
        Guid[] chapterIds,
        bool useAiReplacement = true,
        bool useAiDetection = true)
    {
        var userId = BindHubUser();
        if (userId == Guid.Empty)
        {
            await Clients.Caller.SendAsync("SensitiveCheckFailed", new
            {
                sessionId = sessionId.ToString(),
                message = "未识别到登录用户，请重新登录。"
            });
            return;
        }

        if (chapterIds is null || chapterIds.Length == 0)
        {
            await Clients.Caller.SendAsync("SensitiveCheckFailed", new
            {
                sessionId = sessionId.ToString(),
                message = "请至少选择一章。"
            });
            return;
        }

        try
        {
            await Clients.Caller.SendAsync("SensitiveCheckStarted", new
            {
                sessionId = sessionId.ToString(),
                novelId = novelId.ToString(),
                totalChapters = chapterIds.Length
            }, Context.ConnectionAborted);

            var reporter = new HubSensitiveWordCheckReporter(Clients.Caller, sessionId);
            var request = new CheckSensitiveWordsRequest(
                chapterIds,
                useAiReplacement,
                useAiDetection);

            var result = await _novelService.CheckSensitiveWordsAsync(
                userId, novelId, request, reporter, Context.ConnectionAborted);

            await Clients.Caller.SendAsync("SensitiveCheckCompleted", new
            {
                sessionId = sessionId.ToString(),
                result
            }, Context.ConnectionAborted);
        }
        catch (OperationCanceledException) when (Context.ConnectionAborted.IsCancellationRequested)
        {
            await Clients.Caller.SendAsync("SensitiveCheckFailed", new
            {
                sessionId = sessionId.ToString(),
                message = "敏感词校验已取消。"
            });
        }
        catch (OperationCanceledException ex)
        {
            var message = FormatRemoteTimeoutMessage(ex)
                ?? "模型响应超时。请在 系统 → AI 模型配置 → 写作 中将超时设为 600 秒以上后重试。";
            await Clients.Caller.SendAsync("SensitiveCheckFailed", new
            {
                sessionId = sessionId.ToString(),
                message
            });
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("SensitiveCheckFailed", new
            {
                sessionId = sessionId.ToString(),
                message = FormatHubErrorMessage(ex)
            });
        }
    }

    private async Task EmitJobStarted(NovelJobItem job)
    {
        await Clients.Caller.SendAsync("JobStarted", new
        {
            jobId = job.Id.ToString(),
            jobType = job.JobType,
            novelId = job.NovelId.ToString(),
            chapterId = job.ChapterId?.ToString(),
            status = job.Status,
            streamText = job.StreamText
        });
    }

    private Task EmitStreamChunk(Guid jobId, string operation, string text, bool done)
    {
        return Clients.Caller.SendAsync("AiStreamChunk", new AiStreamChunk(jobId, operation, text, done));
    }

    private static string FormatHubErrorMessage(Exception ex)
    {
        var timeout = FormatRemoteTimeoutMessage(ex);
        if (timeout is not null) return timeout;
        return ex.Message;
    }

    private static string? FormatRemoteTimeoutMessage(Exception ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            if (current is TimeoutException)
            {
                return "模型响应超时。请在 系统 → AI 模型配置 → 写作 中将超时设为 600 秒以上（推理模型建议 900 秒），或减少章节目标字数后重试。";
            }

            if (current is TaskCanceledException && current.Message.Contains("Timeout", StringComparison.OrdinalIgnoreCase))
            {
                return "模型响应超时。请在 系统 → AI 模型配置 → 写作 中将超时设为 600 秒以上（推理模型建议 900 秒），或减少章节目标字数后重试。";
            }
        }

        return null;
    }

    private Guid BindHubUser()
    {
        var userId = GetUserId();
        _hubUserContext.UserId = userId;
        return userId;
    }

    private async Task SafeMarkFailedAsync(Guid userId, Guid jobId, string error)
    {
        try
        {
            await _jobService.MarkFailedAsync(userId, jobId, error);
        }
        catch
        {
            // 避免标记失败时再次抛出，导致 SignalR invoke 只返回泛化错误
        }
    }

    private Guid GetUserId()
    {
        var value = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
    }

    private sealed record ResumeFrameworkCheckpoint(string CreativeBrief, int ChapterCount, int WordCountPerChapter);
    private sealed record ResumePolishCheckpoint(int MinWordCount, string? PolishInstruction);
}
