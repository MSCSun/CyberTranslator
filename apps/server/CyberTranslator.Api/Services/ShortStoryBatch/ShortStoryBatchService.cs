using System.Text;
using System.Text.Json;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Infrastructure.Persistence;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using CyberTranslator.Api.Services.Publish;
namespace CyberTranslator.Api.Services.ShortStoryBatch;

public interface IShortStoryBatchService
{
    Task<ShortStoryBatchDetail> CreateBatchAsync(Guid userId, CreateShortStoryBatchRequest request, CancellationToken ct);
    Task<IReadOnlyList<ShortStoryBatchSummary>> ListBatchesAsync(Guid userId, int page, int pageSize, CancellationToken ct);
    Task<ShortStoryBatchDetail?> GetBatchAsync(Guid userId, Guid batchId, CancellationToken ct);
    Task<IReadOnlyList<ShortStoryBatchItemDto>> ListItemsAsync(Guid userId, Guid batchId, CancellationToken ct);
    Task StartBatchAsync(Guid userId, Guid batchId, CancellationToken ct);
    Task PauseBatchAsync(Guid userId, Guid batchId, CancellationToken ct);
    Task RetryFailedAsync(Guid userId, Guid batchId, CancellationToken ct);
    Task RetryItemAsync(Guid userId, Guid batchId, Guid itemId, CancellationToken ct);
    ImportShortStoryTopicsResult ParseTopicsCsv(string csvText);
    ExportShortStoryTopicsCsvResult SerializeTopicsCsv(IReadOnlyList<ShortStoryBatchTopicInput> items);
    Task<SuggestShortStoryTopicsResult> SuggestTopicsAsync(Guid userId, SuggestShortStoryTopicsRequest request, CancellationToken ct);
    IAsyncEnumerable<string> StreamSuggestTopicsAsync(Guid userId, SuggestShortStoryTopicsRequest request, CancellationToken ct);
    Task<BatchCampaignPublishResult> PublishCampaignAsync(Guid userId, Guid batchId, BatchCampaignPublishRequest request, CancellationToken ct);
    Task ProcessDueItemsAsync(CancellationToken ct);
}

public sealed class ShortStoryBatchService : IShortStoryBatchService
{
    private readonly IShortStoryBatchStore _store;
    private readonly INovelService _novelService;
    private readonly INovelJobService _jobService;
    private readonly IPublishPlatformService _publishService;
    private readonly INovelOllamaService _ollama;
    private readonly IHubUserContext _hubUserContext;

    public ShortStoryBatchService(
        IShortStoryBatchStore store,
        INovelService novelService,
        INovelJobService jobService,
        IPublishPlatformService publishService,
        INovelOllamaService ollama,
        IHubUserContext hubUserContext)
    {
        _store = store;
        _novelService = novelService;
        _jobService = jobService;
        _publishService = publishService;
        _ollama = ollama;
        _hubUserContext = hubUserContext;
    }

    public async Task<ShortStoryBatchDetail> CreateBatchAsync(
        Guid userId, CreateShortStoryBatchRequest request, CancellationToken ct)
    {
        var topics = ResolveTopics(request);
        if (topics.Count == 0)
            throw new InvalidOperationException("请提供 targetCount 或 items 选题列表。");

        var now = DateTime.UtcNow;
        var runId = Guid.NewGuid();
        var run = new ShortStoryBatchRunEntity
        {
            Id = runId,
            UserId = userId,
            Name = string.IsNullOrWhiteSpace(request.Name)
                ? $"批量短篇 {now:yyyy-MM-dd HH:mm}"
                : request.Name.Trim(),
            TargetCount = topics.Count,
            SkillIdsJson = request.SkillIds is { Length: > 0 }
                ? JsonSerializer.Serialize(request.SkillIds)
                : null,
            AudienceGender = request.AudienceGender,
            MaxWordCount = Math.Clamp(request.MaxWordCount, 1000, 50000),
            Concurrency = Math.Clamp(request.Concurrency, 1, 2),
            AutoPolish = request.AutoPolish,
            AutoPublishPlatformsJson = request.AutoPublishPlatforms is { Length: > 0 }
                ? JsonSerializer.Serialize(request.AutoPublishPlatforms)
                : null,
            PublishIntervalMinutes = Math.Max(0, request.PublishIntervalMinutes),
            Status = 0,
            CreatedAt = now,
            UpdatedAt = now
        };
        await _store.CreateRunAsync(run);

        var items = topics.Select((t, i) => new ShortStoryBatchItemEntity
        {
            Id = Guid.NewGuid(),
            BatchRunId = runId,
            UserId = userId,
            SortOrder = i + 1,
            Title = t.Title.Trim(),
            Overview = t.Overview.Trim(),
            Genre = t.Genre,
            Tags = t.Tags,
            Status = 0,
            CreatedAt = now,
            UpdatedAt = now
        }).ToList();
        await _store.AddItemsAsync(items);

        return await BuildDetailAsync(run, ct);
    }

    public async Task<IReadOnlyList<ShortStoryBatchSummary>> ListBatchesAsync(
        Guid userId, int page, int pageSize, CancellationToken ct)
    {
        var runs = await _store.ListRunsAsync(userId, page, pageSize);
        var result = new List<ShortStoryBatchSummary>();
        foreach (var run in runs)
        {
            result.Add(await BuildSummaryAsync(run, ct));
        }
        return result;
    }

    public async Task<ShortStoryBatchDetail?> GetBatchAsync(Guid userId, Guid batchId, CancellationToken ct)
    {
        var run = await _store.FindRunAsync(userId, batchId);
        return run is null ? null : await BuildDetailAsync(run, ct);
    }

    public async Task<IReadOnlyList<ShortStoryBatchItemDto>> ListItemsAsync(
        Guid userId, Guid batchId, CancellationToken ct)
    {
        var run = await _store.FindRunAsync(userId, batchId)
            ?? throw new InvalidOperationException("战役不存在。");
        var items = await _store.ListItemsAsync(run.Id);
        return items.Select(ToItemDto).ToList();
    }

    public async Task StartBatchAsync(Guid userId, Guid batchId, CancellationToken ct)
    {
        var run = await _store.FindRunAsync(userId, batchId)
            ?? throw new InvalidOperationException("战役不存在。");
        if (run.Status is 1) return;
        run.Status = 1;
        run.StartedAt ??= DateTime.UtcNow;
        run.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateRunAsync(run);
    }

    public async Task PauseBatchAsync(Guid userId, Guid batchId, CancellationToken ct)
    {
        var run = await _store.FindRunAsync(userId, batchId)
            ?? throw new InvalidOperationException("战役不存在。");
        run.Status = 2;
        run.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateRunAsync(run);
    }

    public async Task RetryFailedAsync(Guid userId, Guid batchId, CancellationToken ct)
    {
        var run = await _store.FindRunAsync(userId, batchId)
            ?? throw new InvalidOperationException("战役不存在。");
        var items = await _store.ListItemsAsync(run.Id);
        var failed = items.Where(i => i.Status is 5 or 6).ToList();
        if (failed.Count == 0)
            throw new InvalidOperationException("没有可重试的失败项。");

        foreach (var item in failed)
        {
            item.Status = 0;
            item.Error = null;
            item.CompletedAt = null;
            item.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateItemAsync(item);
        }
        run.Status = 1;
        run.CompletedAt = null;
        run.UpdatedAt = DateTime.UtcNow;
        if (run.StartedAt is null) run.StartedAt = DateTime.UtcNow;
        await _store.UpdateRunAsync(run);
    }

    public async Task RetryItemAsync(Guid userId, Guid batchId, Guid itemId, CancellationToken ct)
    {
        var run = await _store.FindRunAsync(userId, batchId)
            ?? throw new InvalidOperationException("战役不存在。");
        var item = await _store.FindItemAsync(userId, itemId)
            ?? throw new InvalidOperationException("条目不存在。");
        if (item.BatchRunId != batchId)
            throw new InvalidOperationException("条目不属于该战役。");
        if (item.Status is not (5 or 6))
            throw new InvalidOperationException("仅失败或待复核的条目可重试。");

        item.Status = 0;
        item.Error = null;
        item.CompletedAt = null;
        item.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateItemAsync(item);

        run.Status = 1;
        run.CompletedAt = null;
        run.UpdatedAt = DateTime.UtcNow;
        if (run.StartedAt is null) run.StartedAt = DateTime.UtcNow;
        await _store.UpdateRunAsync(run);
    }

    public ImportShortStoryTopicsResult ParseTopicsCsv(string csvText)
    {
        var items = ShortStoryBatchCsvParser.Parse(csvText);
        return new ImportShortStoryTopicsResult(items, items.Count);
    }

    public ExportShortStoryTopicsCsvResult SerializeTopicsCsv(IReadOnlyList<ShortStoryBatchTopicInput> items)
        => new(ShortStoryBatchCsvParser.Serialize(items));

    public async Task<SuggestShortStoryTopicsResult> SuggestTopicsAsync(
        Guid userId, SuggestShortStoryTopicsRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Material))
            throw new InvalidOperationException("请填写创作方向或素材描述。");

        var count = Math.Clamp(request.Count, 3, 30);
        var sb = new StringBuilder();
        await foreach (var chunk in StreamSuggestTopicsAsync(userId, request with { Count = count }, ct))
        {
            sb.Append(chunk);
        }

        var interaction = sb.ToString();
        var topics = _ollama.ParseSuggestShortStoryTopicsResponse(interaction);
        if (topics.Count == 0)
            throw new InvalidOperationException("AI 未返回有效选题，请调整创作方向后重试。");

        return new SuggestShortStoryTopicsResult(topics, interaction);
    }

    public async IAsyncEnumerable<string> StreamSuggestTopicsAsync(
        Guid userId, SuggestShortStoryTopicsRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        _ = userId;
        if (string.IsNullOrWhiteSpace(request.Material))
            throw new InvalidOperationException("请填写创作方向或素材描述。");

        var count = Math.Clamp(request.Count, 3, 30);
        await foreach (var chunk in _ollama.StreamSuggestShortStoryTopicsRawAsync(
            request.Material.Trim(), count, request.AudienceGender, request.GenreHint, ct))
        {
            yield return chunk;
        }
    }

    public async Task<BatchCampaignPublishResult> PublishCampaignAsync(
        Guid userId, Guid batchId, BatchCampaignPublishRequest request, CancellationToken ct)
    {
        var run = await _store.FindRunAsync(userId, batchId)
            ?? throw new InvalidOperationException("战役不存在。");
        var platforms = request.Platforms?.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).Distinct().ToArray() ?? [];
        if (platforms.Length == 0)
            throw new InvalidOperationException("请至少选择一个发布平台。");

        var items = await _store.ListItemsAsync(run.Id);
        var publishable = items.Where(i => i.Status == 4 && i.NovelId is not null).ToList();
        if (publishable.Count == 0)
            throw new InvalidOperationException("该战役暂无已完成且已关联书本的短篇。");

        var tasksCreated = 0;
        var offsetMinutes = 0;
        var interval = Math.Max(1, request.PublishIntervalMinutes);
        foreach (var item in publishable)
        {
            foreach (var platform in platforms)
            {
                await _publishService.SubmitPublishAsync(
                    userId, item.NovelId!.Value, platform,
                    new SubmitPlatformPublishRequest("draft"),
                    scheduledAt: DateTime.UtcNow.AddMinutes(offsetMinutes),
                    ct: ct);
                tasksCreated++;
                offsetMinutes += interval;
            }
        }

        return new BatchCampaignPublishResult(tasksCreated, publishable.Count);
    }

    public async Task ProcessDueItemsAsync(CancellationToken ct)
    {
        // Free 档常见 1 RPM：每轮只取 1 条，避免短时间打爆远端
        var pending = await _store.ListPendingItemsAsync(1);
        foreach (var item in pending)
        {
            if (ct.IsCancellationRequested) break;
            await ProcessItemAsync(item, ct);
            // 篇与篇之间由 RemoteApiRateGate 排队；此处仅作短间隔让出线程
            if (!ct.IsCancellationRequested)
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
        }

        var runs = await _store.ListRunningRunsAsync();
        foreach (var run in runs)
        {
            var pendingCount = await _store.CountItemsByStatusAsync(run.Id, 0);
            var activeCount = await _store.CountActiveItemsAsync(run.Id);
            if (pendingCount == 0 && activeCount == 0)
            {
                run.Status = 3;
                run.CompletedAt = DateTime.UtcNow;
                run.UpdatedAt = DateTime.UtcNow;
                await _store.UpdateRunAsync(run);
            }
        }
    }

    private async Task ProcessItemAsync(ShortStoryBatchItemEntity item, CancellationToken ct)
    {
        var run = await _store.FindRunAsync(item.UserId, item.BatchRunId);
        if (run is null || run.Status != 1) return;

        var previousUserId = _hubUserContext.UserId;
        _hubUserContext.UserId = item.UserId;
        try
        {
            item.Status = 1;
            item.Error = null;
            item.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateItemAsync(item);

            var skillIds = DeserializeGuids(run.SkillIdsJson);
            var createResult = await _novelService.CreateShortStoryAsync(item.UserId, new CreateShortStoryRequest(
                item.Title, item.Overview, item.Genre, run.AudienceGender,
                string.IsNullOrWhiteSpace(item.Tags) ? null : item.Tags.Split(',', StringSplitOptions.TrimEntries),
                skillIds,
                run.MaxWordCount), ct);

            item.NovelId = createResult.NovelId;
            item.ChapterId = createResult.ChapterId;
            item.Status = 2;
            item.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateItemAsync(item);

            var job = await _jobService.CreateJobAsync(
                item.UserId, createResult.NovelId, "chapter_content", createResult.ChapterId, ct: ct);
            await _novelService.GenerateShortStoryContentHeadlessAsync(
                item.UserId, createResult.NovelId, createResult.ChapterId, job.Id, ct);

            if (run.AutoPolish)
            {
                item.Status = 3;
                item.UpdatedAt = DateTime.UtcNow;
                await _store.UpdateItemAsync(item);
                await _novelService.PolishChapterAsync(item.UserId, createResult.NovelId, createResult.ChapterId,
                    new PolishChapterRequest(null, null), ct);
            }

            var quality = await _novelService.ValidateShortStoryContentQualityAsync(
                item.UserId, createResult.NovelId, createResult.ChapterId, ct);
            if (!quality.Passed)
            {
                item.Status = 6;
                item.Error = string.Join("; ", quality.Issues);
                item.CompletedAt = DateTime.UtcNow;
                item.UpdatedAt = DateTime.UtcNow;
                await _store.UpdateItemAsync(item);
                return;
            }

            item.Status = 4;
            item.CompletedAt = DateTime.UtcNow;
            item.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateItemAsync(item);

            await EnqueueAutoPublishAsync(run, item, ct);
        }
            catch (RemoteApiRateLimitException ex)
            {
                // 尚未创建书本时可安全重新入队；已创建则标失败，避免重复建书
                if (item.NovelId is null)
                {
                    item.Status = 0;
                    item.Error = $"限流排队中，将自动重试：{ex.Message}";
                    item.CompletedAt = null;
                }
                else
                {
                    item.Status = 5;
                    item.Error = ex.Message;
                }

                item.UpdatedAt = DateTime.UtcNow;
                await _store.UpdateItemAsync(item);
            }
            catch (Exception ex)
            {
                item.Status = 5;
                item.Error = ex.Message;
                item.UpdatedAt = DateTime.UtcNow;
                await _store.UpdateItemAsync(item);
            }
        finally
        {
            _hubUserContext.UserId = previousUserId;
        }
    }

    private async Task EnqueueAutoPublishAsync(
        ShortStoryBatchRunEntity run, ShortStoryBatchItemEntity item, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(run.AutoPublishPlatformsJson)
            || item.NovelId is null || item.ChapterId is null)
            return;

        var platforms = JsonSerializer.Deserialize<string[]>(run.AutoPublishPlatformsJson) ?? [];
        var offsetMinutes = 0;
        foreach (var platform in platforms.Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            await _publishService.SubmitPublishAsync(
                item.UserId, item.NovelId.Value, platform.Trim(),
                new SubmitPlatformPublishRequest("draft"),
                scheduledAt: DateTime.UtcNow.AddMinutes(offsetMinutes),
                ct: ct);
            offsetMinutes += Math.Max(1, run.PublishIntervalMinutes);
        }
    }

    private static List<ShortStoryBatchTopicInput> ResolveTopics(CreateShortStoryBatchRequest request)
    {
        if (request.Items is { Count: > 0 })
            return request.Items.ToList();

        var count = request.TargetCount ?? 0;
        if (count <= 0) return [];

        return Enumerable.Range(1, count).Select(i => new ShortStoryBatchTopicInput(
            $"短篇 #{i}", $"待填写概要 — 批量项 {i}", request.Items?.FirstOrDefault()?.Genre, null)).ToList();
    }

    private async Task<ShortStoryBatchSummary> BuildSummaryAsync(ShortStoryBatchRunEntity run, CancellationToken ct)
    {
        return new ShortStoryBatchSummary(
            run.Id, run.Name, run.TargetCount, run.Status,
            await _store.CountItemsByStatusAsync(run.Id, 0),
            await _store.CountActiveItemsAsync(run.Id),
            await _store.CountItemsByStatusAsync(run.Id, 4),
            await _store.CountItemsByStatusAsync(run.Id, 5),
            run.CreatedAt, run.StartedAt, run.CompletedAt);
    }

    private async Task<ShortStoryBatchDetail> BuildDetailAsync(ShortStoryBatchRunEntity run, CancellationToken ct)
    {
        var platforms = string.IsNullOrWhiteSpace(run.AutoPublishPlatformsJson)
            ? Array.Empty<string>()
            : JsonSerializer.Deserialize<string[]>(run.AutoPublishPlatformsJson) ?? [];
        return new ShortStoryBatchDetail(
            run.Id, run.Name, run.TargetCount, run.Status,
            run.AudienceGender, run.MaxWordCount, run.Concurrency, run.AutoPolish,
            platforms, run.PublishIntervalMinutes,
            DeserializeGuids(run.SkillIdsJson),
            await _store.CountItemsByStatusAsync(run.Id, 0),
            await _store.CountActiveItemsAsync(run.Id),
            await _store.CountItemsByStatusAsync(run.Id, 4),
            await _store.CountItemsByStatusAsync(run.Id, 5),
            await _store.CountItemsByStatusAsync(run.Id, 6),
            run.CreatedAt, run.StartedAt, run.CompletedAt);
    }

    private static ShortStoryBatchItemDto ToItemDto(ShortStoryBatchItemEntity item) => new(
        item.Id, item.SortOrder, item.Title, item.Overview, item.Genre, item.Tags,
        item.NovelId, item.Status, item.Error, item.CreatedAt, item.CompletedAt);

    private static Guid[] DeserializeGuids(string? json)
        => string.IsNullOrWhiteSpace(json) ? [] : JsonSerializer.Deserialize<Guid[]>(json) ?? [];
}
