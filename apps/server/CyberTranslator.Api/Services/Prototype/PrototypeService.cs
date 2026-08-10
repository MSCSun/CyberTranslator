using CyberTranslator.Core.Llm;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using CyberTranslator.Api.Hubs;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;
using Microsoft.AspNetCore.SignalR;

namespace CyberTranslator.Api.Services.Prototype;

public interface IPrototypeProgressNotifier
{
    Task NotifyStartedAsync(Guid userId, PrototypeGenerationSummary generation, CancellationToken ct);
    Task NotifyEventAsync(Guid userId, Guid generationId, PrototypeEventItem evt, CancellationToken ct);
    Task NotifyPlanReadyAsync(Guid userId, PrototypeGenerationDetail detail, CancellationToken ct);
    Task NotifyScreenProgressAsync(Guid userId, Guid generationId, object payload, CancellationToken ct);
    Task NotifyCompletedAsync(Guid userId, PrototypeGenerationDetail detail, CancellationToken ct);
    Task NotifyFailedAsync(Guid userId, Guid generationId, string message, CancellationToken ct);
}

public sealed class PrototypeHubProgressNotifier : IPrototypeProgressNotifier
{
    private readonly IHubContext<PrototypeHub> _hub;

    public PrototypeHubProgressNotifier(IHubContext<PrototypeHub> hub) => _hub = hub;

    public Task NotifyStartedAsync(Guid userId, PrototypeGenerationSummary generation, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("PrototypeStarted", generation, ct);

    public Task NotifyEventAsync(Guid userId, Guid generationId, PrototypeEventItem evt, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("PrototypeEvent", new { generationId, @event = evt }, ct);

    public Task NotifyPlanReadyAsync(Guid userId, PrototypeGenerationDetail detail, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("PrototypePlanReady", detail, ct);

    public Task NotifyScreenProgressAsync(Guid userId, Guid generationId, object payload, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("PrototypeScreenProgress", new { generationId, payload }, ct);

    public Task NotifyCompletedAsync(Guid userId, PrototypeGenerationDetail detail, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("PrototypeCompleted", detail, ct);

    public Task NotifyFailedAsync(Guid userId, Guid generationId, string message, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("PrototypeFailed", new { generationId, message }, ct);
}

public interface IPrototypeService
{
    Task<PrototypeProjectDetail> CreateProjectAsync(Guid userId, CreatePrototypeProjectRequest request, CancellationToken ct);
    Task<IReadOnlyList<PrototypeProjectSummary>> ListProjectsAsync(Guid userId, CancellationToken ct);
    Task<PrototypeProjectDetail?> GetProjectAsync(Guid userId, Guid projectId, CancellationToken ct);
    Task<PrototypeProjectDetail?> UpdateProjectAsync(Guid userId, Guid projectId, UpdatePrototypeProjectRequest request, CancellationToken ct);
    Task<bool> DeleteProjectAsync(Guid userId, Guid projectId, CancellationToken ct);
    Task<PrototypeGenerationSummary> QueueGenerateAsync(Guid userId, Guid projectId, GeneratePrototypeRequest request, CancellationToken ct);
    Task<PrototypeGenerationDetail?> ConfirmPlanAsync(Guid userId, Guid generationId, ConfirmPrototypePlanRequest request, CancellationToken ct);
    Task<PrototypeGenerationDetail?> UpdatePlanAsync(Guid userId, Guid generationId, UpdatePrototypePlanRequest request, CancellationToken ct);
    Task<PrototypeGenerationDetail?> ResumeScreensAsync(Guid userId, Guid generationId, ResumePrototypeScreensRequest request, CancellationToken ct);
    Task<PrototypeGenerationDetail?> GetGenerationAsync(Guid userId, Guid generationId, CancellationToken ct);
    Task ProcessGenerationAsync(Guid userId, Guid generationId, CancellationToken ct);
    Task ProcessBatchScreensAsync(Guid userId, Guid generationId, CancellationToken ct);
}

public sealed class PrototypeService : IPrototypeService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>进行中的批量页面生成，用于续跑时取消卡住的任务。</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, CancellationTokenSource> BatchTokens = new();

    private readonly IPrototypeStore _store;
    private readonly ModelRouter _router;
    private readonly IPrototypeProgressNotifier _notifier;
    private readonly IPrototypeSkillService _skillService;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PrototypeService> _logger;

    public PrototypeService(
        IPrototypeStore store,
        ModelRouter router,
        IPrototypeProgressNotifier notifier,
        IPrototypeSkillService skillService,
        IServiceScopeFactory scopeFactory,
        ILogger<PrototypeService> logger)
    {
        _store = store;
        _router = router;
        _notifier = notifier;
        _skillService = skillService;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task<PrototypeProjectDetail> CreateProjectAsync(
        Guid userId, CreatePrototypeProjectRequest request, CancellationToken ct)
    {
        var idea = (request.Idea ?? "").Trim();
        if (string.IsNullOrWhiteSpace(idea))
            throw new InvalidOperationException("请输入想法描述。");

        var title = string.IsNullOrWhiteSpace(request.Title)
            ? (idea.Length > 24 ? idea[..24] + "…" : idea)
            : request.Title.Trim();

        var project = new PrototypeProjectEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = title,
            Idea = idea,
            Status = PrototypeProjectStatus.Draft,
            CreatedAt = DateTime.UtcNow
        };
        await _store.CreateProjectAsync(project);
        return (await GetProjectAsync(userId, project.Id, ct))!;
    }

    public async Task<IReadOnlyList<PrototypeProjectSummary>> ListProjectsAsync(Guid userId, CancellationToken ct)
    {
        var projects = await _store.ListProjectsAsync(userId);
        var list = new List<PrototypeProjectSummary>();
        foreach (var p in projects)
        {
            var gens = await _store.ListGenerationsAsync(p.Id);
            list.Add(new PrototypeProjectSummary(
                p.Id,
                p.Title,
                p.Idea.Length > 80 ? p.Idea[..80] + "…" : p.Idea,
                p.Status,
                gens.Count,
                p.CreatedAt,
                p.UpdatedAt));
        }

        return list;
    }

    public async Task<PrototypeProjectDetail?> GetProjectAsync(Guid userId, Guid projectId, CancellationToken ct)
    {
        var project = await _store.FindProjectAsync(userId, projectId);
        if (project is null) return null;
        var gens = await _store.ListGenerationsAsync(projectId);
        return MapProject(project, gens);
    }

    public async Task<PrototypeProjectDetail?> UpdateProjectAsync(
        Guid userId, Guid projectId, UpdatePrototypeProjectRequest request, CancellationToken ct)
    {
        var project = await _store.FindProjectAsync(userId, projectId);
        if (project is null) return null;
        if (!string.IsNullOrWhiteSpace(request.Title)) project.Title = request.Title.Trim();
        if (request.Idea is not null)
        {
            var idea = request.Idea.Trim();
            if (string.IsNullOrWhiteSpace(idea)) throw new InvalidOperationException("想法不能为空。");
            project.Idea = idea;
        }

        project.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateProjectAsync(project);
        return await GetProjectAsync(userId, projectId, ct);
    }

    public Task<bool> DeleteProjectAsync(Guid userId, Guid projectId, CancellationToken ct) =>
        _store.DeleteProjectAsync(userId, projectId);

    public async Task<PrototypeGenerationSummary> QueueGenerateAsync(
        Guid userId, Guid projectId, GeneratePrototypeRequest request, CancellationToken ct)
    {
        var project = await _store.FindProjectAsync(userId, projectId)
            ?? throw new InvalidOperationException("项目不存在。");

        var idea = string.IsNullOrWhiteSpace(request.Idea) ? project.Idea : request.Idea.Trim();
        if (string.IsNullOrWhiteSpace(idea))
            throw new InvalidOperationException("请输入想法描述。");

        var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.UiPrototype, ct);
        if (!resolved.IsRemote)
            throw new InvalidOperationException("请在「AI 模型配置」中为「UI 原型」绑定 DeepSeek。");

        var mode = string.Equals(request.Mode, PrototypeGenerationMode.Single, StringComparison.OrdinalIgnoreCase)
            ? PrototypeGenerationMode.Single
            : PrototypeGenerationMode.Suite;

        if (!string.IsNullOrWhiteSpace(request.Idea))
            project.Idea = idea;

        var skillId = await _skillService.ResolveSkillIdAsync(userId, request.SkillId, ct);
        project.SkillId = skillId;

        project.Status = PrototypeProjectStatus.Generating;
        project.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateProjectAsync(project);

        var generation = new PrototypeGenerationEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            IdeaSnapshot = idea,
            SkillId = skillId,
            Status = PrototypeGenerationStatus.Pending,
            Progress = 0,
            CurrentStep = mode == PrototypeGenerationMode.Suite ? "planning" : "queued",
            Mode = mode,
            ModelName = $"{resolved.ProviderName}/{resolved.ModelName}",
            CreatedAt = DateTime.UtcNow
        };
        await _store.CreateGenerationAsync(generation);

        var summary = MapGenerationSummary(generation);
        await _notifier.NotifyStartedAsync(userId, summary, ct);

        _ = Task.Run(async () =>
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var svc = scope.ServiceProvider.GetRequiredService<IPrototypeService>();
                await svc.ProcessGenerationAsync(userId, generation.Id, CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Prototype generation {Id} background failed", generation.Id);
            }
        }, CancellationToken.None);

        return summary;
    }

    public async Task<PrototypeGenerationDetail?> ConfirmPlanAsync(
        Guid userId, Guid generationId, ConfirmPrototypePlanRequest request, CancellationToken ct)
    {
        var gen = await _store.FindGenerationAsync(generationId);
        if (gen is null) return null;
        var project = await _store.FindProjectAsync(userId, gen.ProjectId);
        if (project is null) return null;

        if (gen.Status != PrototypeGenerationStatus.AwaitingConfirm)
            throw new InvalidOperationException("当前生成不在待确认状态。");

        if (!request.Approved)
        {
            gen.Status = PrototypeGenerationStatus.Failed;
            gen.CurrentStep = "cancelled";
            gen.ErrorMessage = "用户取消了页面规划。";
            gen.CompletedAt = DateTime.UtcNow;
            await _store.UpdateGenerationAsync(gen);
            project.Status = PrototypeProjectStatus.Failed;
            project.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateProjectAsync(project);
            await EmitAsync(userId, gen.Id, "info", "已取消规划", ct);
            return await GetGenerationAsync(userId, gen.Id, ct);
        }

        if (!string.IsNullOrWhiteSpace(gen.PlanJson) && request.Answers is { Count: > 0 })
        {
            var plan = JsonSerializer.Deserialize<PrototypePlanDocument>(gen.PlanJson, JsonOptions)
                       ?? new PrototypePlanDocument();
            foreach (var answer in request.Answers)
            {
                var q = plan.Questions?.FirstOrDefault(x =>
                    string.Equals(x.Id, answer.QuestionId, StringComparison.OrdinalIgnoreCase));
                if (q is not null) q.Answer = answer.Answer;
            }

            if (!string.IsNullOrWhiteSpace(request.ExtraNote))
                plan.ExtraNote = request.ExtraNote.Trim();

            gen.PlanJson = JsonSerializer.Serialize(plan, JsonOptions);
            gen.AnalysisText = BuildAnalysisFromPlan(plan);
        }
        else if (!string.IsNullOrWhiteSpace(request.ExtraNote) && !string.IsNullOrWhiteSpace(gen.PlanJson))
        {
            var plan = JsonSerializer.Deserialize<PrototypePlanDocument>(gen.PlanJson, JsonOptions)
                       ?? new PrototypePlanDocument();
            plan.ExtraNote = request.ExtraNote.Trim();
            gen.PlanJson = JsonSerializer.Serialize(plan, JsonOptions);
        }

        var screens = BuildPendingScreens(gen.PlanJson);
        gen.ScreensJson = JsonSerializer.Serialize(screens, JsonOptions);
        gen.Status = PrototypeGenerationStatus.Running;
        gen.CurrentStep = "generating_screens";
        gen.Progress = 0.2;
        await _store.UpdateGenerationAsync(gen);
        await EmitAsync(userId, gen.Id, "step", $"已确认规划，开始批量生成 {screens.Count} 个页面…", ct);

        StartBatchJob(userId, generationId);

        return await GetGenerationAsync(userId, gen.Id, ct);
    }

    public async Task<PrototypeGenerationDetail?> UpdatePlanAsync(
        Guid userId, Guid generationId, UpdatePrototypePlanRequest request, CancellationToken ct)
    {
        var gen = await _store.FindGenerationAsync(generationId);
        if (gen is null) return null;
        var project = await _store.FindProjectAsync(userId, gen.ProjectId);
        if (project is null) return null;

        if (gen.Status is PrototypeGenerationStatus.Running or PrototypeGenerationStatus.Pending)
            throw new InvalidOperationException("生成进行中，请待暂停或失败后再改规划。");

        if (request.Pages is null || request.Pages.Count == 0)
            throw new InvalidOperationException("请至少保留一个页面节点。");

        var existing = JsonSerializer.Deserialize<PrototypePlanDocument>(gen.PlanJson ?? "{}", JsonOptions)
                       ?? new PrototypePlanDocument();

        var pages = new List<PrototypePlanPage>();
        var usedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in request.Pages)
        {
            var title = (raw.Title ?? "").Trim();
            if (string.IsNullOrWhiteSpace(title))
                title = "未命名页面";

            var key = string.IsNullOrWhiteSpace(raw.Key)
                ? SlugifyPageKey(title)
                : raw.Key.Trim();
            if (string.IsNullOrWhiteSpace(key))
                key = Guid.NewGuid().ToString("N")[..8];

            var baseKey = key;
            var n = 2;
            while (!usedKeys.Add(key))
            {
                key = $"{baseKey}-{n}";
                n++;
            }

            pages.Add(new PrototypePlanPage
            {
                Key = key,
                Title = title,
                Description = raw.Description?.Trim() ?? "",
                FlowsTo = raw.FlowsTo?
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList()
            });
        }

        // 校正 flowsTo：只保留仍存在的页面 key
        var keySet = pages.Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var p in pages)
        {
            if (p.FlowsTo is null) continue;
            p.FlowsTo = p.FlowsTo.Where(k => keySet.Contains(k)).ToList();
        }

        var plan = new PrototypePlanDocument
        {
            AppName = string.IsNullOrWhiteSpace(request.AppName) ? existing.AppName : request.AppName.Trim(),
            Summary = string.IsNullOrWhiteSpace(request.Summary) ? existing.Summary : request.Summary.Trim(),
            Pages = pages,
            Questions = existing.Questions,
            ExtraNote = request.ExtraNote?.Trim() ?? existing.ExtraNote
        };

        gen.PlanJson = JsonSerializer.Serialize(plan, JsonOptions);
        gen.AnalysisText = BuildAnalysisFromPlan(plan);

        var existingScreens = JsonSerializer.Deserialize<List<PrototypeScreenItem>>(gen.ScreensJson ?? "[]", JsonOptions)
                              ?? [];
        var mergedScreens = MergeScreensFromPlan(existingScreens, plan, gen.Status);
        gen.ScreensJson = JsonSerializer.Serialize(mergedScreens, JsonOptions);
        await _store.UpdateGenerationAsync(gen);

        project.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateProjectAsync(project);

        var added = mergedScreens.Count(s =>
            string.Equals(s.Status, "pending", StringComparison.OrdinalIgnoreCase) &&
            !existingScreens.Any(e =>
                string.Equals(e.Key, s.Key, StringComparison.OrdinalIgnoreCase) &&
                IsScreenCompleted(e)));
        await EmitAsync(userId, gen.Id, "plan",
            $"已保存页面规划（{plan.Pages.Count} 页" +
            (added > 0 ? $"，新增待生成 {added} 页" : "") + "）", ct);

        return await GetGenerationAsync(userId, gen.Id, ct);
    }

    private static string SlugifyPageKey(string title)
    {
        var ascii = Regex.Replace(title.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        if (!string.IsNullOrWhiteSpace(ascii)) return ascii.Length > 24 ? ascii[..24] : ascii;
        return "page-" + Guid.NewGuid().ToString("N")[..6];
    }

    /// <summary>
    /// 按规划页合并 screens：新页→pending；已有页更新标题说明并保留生成结果；删除的未完成页移除。
    /// </summary>
    private static List<PrototypeScreenItem> MergeScreensFromPlan(
        List<PrototypeScreenItem> existing,
        PrototypePlanDocument plan,
        int generationStatus)
    {
        // 待确认阶段：尚未真正生成，直接按规划重建
        if (generationStatus == PrototypeGenerationStatus.AwaitingConfirm)
            return BuildPendingScreensFromPlan(plan);

        var byKey = existing
            .GroupBy(s => s.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var result = new List<PrototypeScreenItem>();
        foreach (var p in plan.Pages)
        {
            var key = p.Key;
            if (byKey.TryGetValue(key, out var old))
            {
                old.Title = p.Title;
                old.Description = p.Description ?? "";
                // 已完成的保留产物；失败/进行中的改回 pending 便于续跑
                if (!IsScreenCompleted(old))
                {
                    if (string.Equals(old.Status, "failed", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(old.Status, "running", StringComparison.OrdinalIgnoreCase))
                    {
                        old.Status = "pending";
                        old.ErrorMessage = null;
                    }
                }

                result.Add(old);
                byKey.Remove(key);
            }
            else
            {
                result.Add(new PrototypeScreenItem
                {
                    Key = key,
                    Title = p.Title,
                    Description = p.Description ?? "",
                    Status = "pending"
                });
            }
        }

        // 规划中已删除、但已生成完成的页：保留以便预览历史
        foreach (var leftover in byKey.Values)
        {
            if (IsScreenCompleted(leftover))
                result.Add(leftover);
        }

        return result;
    }

    private static List<PrototypeScreenItem> BuildPendingScreensFromPlan(PrototypePlanDocument plan) =>
        plan.Pages.Select(p => new PrototypeScreenItem
        {
            Key = string.IsNullOrWhiteSpace(p.Key) ? Guid.NewGuid().ToString("N")[..8] : p.Key.Trim(),
            Title = string.IsNullOrWhiteSpace(p.Title) ? "未命名页面" : p.Title.Trim(),
            Description = p.Description ?? "",
            Status = "pending"
        }).ToList();

    public async Task<PrototypeGenerationDetail?> ResumeScreensAsync(
        Guid userId, Guid generationId, ResumePrototypeScreensRequest request, CancellationToken ct)
    {
        var gen = await _store.FindGenerationAsync(generationId);
        if (gen is null) return null;
        var project = await _store.FindProjectAsync(userId, gen.ProjectId);
        if (project is null) return null;

        if (string.Equals(gen.Mode, PrototypeGenerationMode.Single, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("单页模式不支持按页面续跑，请重新生成。");

        if (gen.Status == PrototypeGenerationStatus.AwaitingConfirm)
            throw new InvalidOperationException("请先确认页面规划后再生成。");

        if (gen.Status == PrototypeGenerationStatus.Pending)
            throw new InvalidOperationException("生成尚未开始，请稍候。");

        var screens = JsonSerializer.Deserialize<List<PrototypeScreenItem>>(gen.ScreensJson ?? "[]", JsonOptions)
                      ?? [];
        if (screens.Count == 0)
            throw new InvalidOperationException("没有可续跑的页面清单，请重新确认规划。");

        if (screens.All(IsScreenCompleted))
            throw new InvalidOperationException("所有页面均已生成完成。");

        var fromKey = request.FromKey?.Trim();
        var fromIndex = string.IsNullOrWhiteSpace(fromKey)
            ? screens.FindIndex(s => !IsScreenCompleted(s))
            : screens.FindIndex(s => string.Equals(s.Key, fromKey, StringComparison.OrdinalIgnoreCase));

        if (fromIndex < 0)
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(fromKey)
                ? "没有未完成的页面。"
                : $"未找到页面：{fromKey}");

        // 从指定页起全部重置，保留之前已完成页
        for (var i = fromIndex; i < screens.Count; i++)
        {
            screens[i].Status = "pending";
            screens[i].FullDocument = null;
            screens[i].Html = null;
            screens[i].Css = null;
            screens[i].ErrorMessage = null;
        }

        gen.ScreensJson = JsonSerializer.Serialize(screens, JsonOptions);
        gen.Status = PrototypeGenerationStatus.Running;
        gen.ErrorMessage = null;
        gen.CompletedAt = null;
        gen.CurrentStep = "generating_screens";
        gen.Progress = 0.2 + (fromIndex / (double)Math.Max(screens.Count, 1)) * 0.7;
        await _store.UpdateGenerationAsync(gen);

        project.Status = PrototypeProjectStatus.Generating;
        project.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateProjectAsync(project);

        var startTitle = screens[fromIndex].Title;
        await EmitAsync(userId, gen.Id, "step",
            $"从「{startTitle}」继续生成（共 {screens.Count - fromIndex} 页）…", ct);

        var summary = MapGenerationSummary(gen);
        await _notifier.NotifyStartedAsync(userId, summary, ct);

        StartBatchJob(userId, generationId);

        return await GetGenerationAsync(userId, gen.Id, ct);
    }

    private void StartBatchJob(Guid userId, Guid generationId)
    {
        // 取消上一轮卡住的批量任务
        if (BatchTokens.TryRemove(generationId, out var previous))
        {
            try { previous.Cancel(); }
            catch { /* ignore */ }
            previous.Dispose();
        }

        var cts = new CancellationTokenSource();
        BatchTokens[generationId] = cts;

        _ = Task.Run(async () =>
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var svc = scope.ServiceProvider.GetRequiredService<IPrototypeService>();
                await svc.ProcessBatchScreensAsync(userId, generationId, cts.Token);
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Prototype batch {Id} cancelled (resume or shutdown)", generationId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Prototype batch {Id} failed", generationId);
            }
            finally
            {
                if (BatchTokens.TryGetValue(generationId, out var current) && ReferenceEquals(current, cts))
                    BatchTokens.TryRemove(generationId, out _);
                cts.Dispose();
            }
        }, CancellationToken.None);
    }

    public async Task<PrototypeGenerationDetail?> GetGenerationAsync(Guid userId, Guid generationId, CancellationToken ct)
    {
        var gen = await _store.FindGenerationAsync(generationId);
        if (gen is null) return null;
        var project = await _store.FindProjectAsync(userId, gen.ProjectId);
        if (project is null) return null;
        var events = await _store.ListEventsAsync(generationId);
        return MapGenerationDetail(gen, events);
    }

    public async Task ProcessGenerationAsync(Guid userId, Guid generationId, CancellationToken ct)
    {
        var gen = await _store.FindGenerationAsync(generationId)
            ?? throw new InvalidOperationException("生成记录不存在。");
        var project = await _store.FindProjectAsync(userId, gen.ProjectId)
            ?? throw new InvalidOperationException("项目不存在。");

        gen.Status = PrototypeGenerationStatus.Running;
        gen.Progress = 0.05;
        await _store.UpdateGenerationAsync(gen);

        try
        {
            var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.UiPrototype, ct);
            if (!resolved.IsRemote)
                throw new InvalidOperationException("请在「AI 模型配置」中为「UI 原型」绑定 DeepSeek。");

            gen.ModelName = $"{resolved.ProviderName}/{resolved.ModelName}";
            await _store.UpdateGenerationAsync(gen);

            if (string.Equals(gen.Mode, PrototypeGenerationMode.Single, StringComparison.OrdinalIgnoreCase))
            {
                await ProcessSingleScreenAsync(userId, project, gen, resolved, ct);
                return;
            }

            await ProcessPlanPhaseAsync(userId, project, gen, resolved, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await FailAsync(userId, project, gen, ex.Message, ct);
        }
    }

    public async Task ProcessBatchScreensAsync(Guid userId, Guid generationId, CancellationToken ct)
    {
        var gen = await _store.FindGenerationAsync(generationId)
            ?? throw new InvalidOperationException("生成记录不存在。");
        var project = await _store.FindProjectAsync(userId, gen.ProjectId)
            ?? throw new InvalidOperationException("项目不存在。");

        try
        {
            var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.UiPrototype, ct);
            if (!resolved.IsRemote)
                throw new InvalidOperationException("请在「AI 模型配置」中为「UI 原型」绑定 DeepSeek。");

            var screens = JsonSerializer.Deserialize<List<PrototypeScreenItem>>(gen.ScreensJson ?? "[]", JsonOptions)
                          ?? [];
            if (screens.Count == 0)
                throw new InvalidOperationException("规划中没有可生成的页面。");

            var plan = JsonSerializer.Deserialize<PrototypePlanDocument>(gen.PlanJson ?? "{}", JsonOptions)
                       ?? new PrototypePlanDocument();
            var skillContent = await _skillService.ResolveSkillContentAsync(userId, gen.SkillId ?? project.SkillId, ct);

            for (var i = 0; i < screens.Count; i++)
            {
                ct.ThrowIfCancellationRequested();

                var screen = screens[i];
                // 续跑时跳过已完成页
                if (IsScreenCompleted(screen))
                    continue;

                screen.Status = "running";
                screen.ErrorMessage = null;
                gen.ScreensJson = JsonSerializer.Serialize(screens, JsonOptions);
                gen.Status = PrototypeGenerationStatus.Running;
                gen.CurrentStep = $"screen:{screen.Key}";
                gen.Progress = 0.2 + (i / (double)screens.Count) * 0.7;
                await _store.UpdateGenerationAsync(gen);
                await EmitAsync(userId, gen.Id, "screen", $"正在生成页面：{screen.Title}", ct,
                    payloadJson: JsonSerializer.Serialize(new { screen.Key, screen.Title, index = i }, JsonOptions));
                await _notifier.NotifyScreenProgressAsync(userId, gen.Id, new
                {
                    key = screen.Key,
                    title = screen.Title,
                    index = i,
                    total = screens.Count,
                    status = "running"
                }, ct);

                var prompt = BuildScreenPrompt(gen.IdeaSnapshot, plan, screen, screens, skillContent);
                var buffer = new StringBuilder();
                await foreach (var chunk in resolved.Client.StreamAsync(prompt, ct, resolved.ModelName))
                {
                    buffer.Append(chunk);
                    if (chunk.Length > 0)
                        await EmitAsync(userId, gen.Id, "chunk", chunk, ct, persistChunk: false);
                }

                ct.ThrowIfCancellationRequested();

                var raw = buffer.ToString();
                var (_, document) = ParseModelOutput(raw);
                var sanitized = NormalizeMobileDocument(SanitizeHtmlDocument(document));
                var (html, css) = SplitHtmlCss(sanitized);

                screen.Status = "completed";
                screen.FullDocument = sanitized;
                screen.Html = html;
                screen.Css = css;
                screen.ErrorMessage = null;
                screens[i] = screen;
                gen.ScreensJson = JsonSerializer.Serialize(screens, JsonOptions);
                await _store.UpdateGenerationAsync(gen);
                await _notifier.NotifyScreenProgressAsync(userId, gen.Id, new
                {
                    key = screen.Key,
                    title = screen.Title,
                    index = i,
                    total = screens.Count,
                    status = "completed"
                }, ct);
            }

            ct.ThrowIfCancellationRequested();

            var first = screens.FirstOrDefault(IsScreenCompleted) ?? screens[0];
            gen.FullDocument = first.FullDocument;
            gen.Html = first.Html;
            gen.Css = first.Css;
            gen.AnalysisText = BuildAnalysisFromPlan(plan);
            gen.Status = PrototypeGenerationStatus.Completed;
            gen.Progress = 1;
            gen.CurrentStep = "completed";
            gen.CompletedAt = DateTime.UtcNow;
            gen.ErrorMessage = null;
            await _store.UpdateGenerationAsync(gen);

            project.Status = PrototypeProjectStatus.Ready;
            project.UpdatedAt = DateTime.UtcNow;
            await _store.UpdateProjectAsync(project);

            var doneCount = screens.Count(IsScreenCompleted);
            await EmitAsync(userId, gen.Id, "done", $"套装原型完成（{doneCount}/{screens.Count} 页）", ct);
            var detail = await GetGenerationAsync(userId, gen.Id, ct);
            if (detail is not null)
                await _notifier.NotifyCompletedAsync(userId, detail, ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await FailAsync(userId, project, gen, ex.Message, ct);
        }
    }

    private static bool IsScreenCompleted(PrototypeScreenItem screen) =>
        string.Equals(screen.Status, "completed", StringComparison.OrdinalIgnoreCase) &&
        !string.IsNullOrWhiteSpace(screen.FullDocument);

    private void MarkRunningScreensFailed(PrototypeGenerationEntity gen, string message)
    {
        try
        {
            var screens = JsonSerializer.Deserialize<List<PrototypeScreenItem>>(gen.ScreensJson ?? "[]", JsonOptions)
                          ?? [];
            var changed = false;
            foreach (var s in screens)
            {
                if (!string.Equals(s.Status, "running", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(s.Status, "pending", StringComparison.OrdinalIgnoreCase))
                    continue;
                // 只把卡住的 running 标失败；pending 保持 pending 便于续跑
                if (!string.Equals(s.Status, "running", StringComparison.OrdinalIgnoreCase))
                    continue;
                s.Status = "failed";
                s.ErrorMessage = message;
                changed = true;
            }

            if (!changed) return;
            gen.ScreensJson = JsonSerializer.Serialize(screens, JsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to mark running screens for generation {Id}", gen.Id);
        }
    }

    private async Task ProcessPlanPhaseAsync(
        Guid userId,
        PrototypeProjectEntity project,
        PrototypeGenerationEntity gen,
        ResolvedModel resolved,
        CancellationToken ct)
    {
        gen.CurrentStep = "planning";
        gen.Progress = 0.1;
        await _store.UpdateGenerationAsync(gen);
        await EmitAsync(userId, gen.Id, "step", "正在规划应包含哪些页面…", ct);

        var skillContent = await _skillService.ResolveSkillContentAsync(userId, gen.SkillId ?? project.SkillId, ct);
        var prompt = BuildPlanPrompt(gen.IdeaSnapshot, skillContent);
        var buffer = new StringBuilder();
        await foreach (var chunk in resolved.Client.StreamAsync(prompt, ct, resolved.ModelName))
        {
            buffer.Append(chunk);
            if (chunk.Length > 0)
                await EmitAsync(userId, gen.Id, "chunk", chunk, ct, persistChunk: false);
        }

        var plan = ParsePlanOutput(buffer.ToString(), gen.IdeaSnapshot);
        gen.PlanJson = JsonSerializer.Serialize(plan, JsonOptions);
        gen.AnalysisText = BuildAnalysisFromPlan(plan);
        gen.ScreensJson = JsonSerializer.Serialize(BuildPendingScreens(gen.PlanJson), JsonOptions);
        gen.Status = PrototypeGenerationStatus.AwaitingConfirm;
        gen.Progress = 0.35;
        gen.CurrentStep = "awaiting_confirm";
        await _store.UpdateGenerationAsync(gen);

        var qCount = plan.Questions?.Count(q => string.IsNullOrWhiteSpace(q.Answer)) ?? 0;
        var msg = qCount > 0
            ? $"已规划 {plan.Pages.Count} 个页面，有 {qCount} 个问题需要你确认。"
            : $"已规划 {plan.Pages.Count} 个页面，请确认后开始批量生成。";
        await EmitAsync(userId, gen.Id, "plan", msg, ct, payloadJson: gen.PlanJson);

        var detail = await GetGenerationAsync(userId, gen.Id, ct);
        if (detail is not null)
            await _notifier.NotifyPlanReadyAsync(userId, detail, ct);
    }

    private async Task ProcessSingleScreenAsync(
        Guid userId,
        PrototypeProjectEntity project,
        PrototypeGenerationEntity gen,
        ResolvedModel resolved,
        CancellationToken ct)
    {
        gen.CurrentStep = "analyzing";
        gen.Progress = 0.15;
        await _store.UpdateGenerationAsync(gen);
        await EmitAsync(userId, gen.Id, "step", $"使用 {gen.ModelName} 生成单页原型…", ct);

        var skillContent = await _skillService.ResolveSkillContentAsync(userId, gen.SkillId ?? project.SkillId, ct);
        var prompt = BuildSinglePrompt(gen.IdeaSnapshot, skillContent);
        var buffer = new StringBuilder();
        await foreach (var chunk in resolved.Client.StreamAsync(prompt, ct, resolved.ModelName))
        {
            buffer.Append(chunk);
            if (chunk.Length > 0)
                await EmitAsync(userId, gen.Id, "chunk", chunk, ct, persistChunk: false);
        }

        var (analysis, document) = ParseModelOutput(buffer.ToString());
        var sanitized = NormalizeMobileDocument(SanitizeHtmlDocument(document));
        var (html, css) = SplitHtmlCss(sanitized);

        gen.AnalysisText = analysis;
        gen.Html = html;
        gen.Css = css;
        gen.FullDocument = sanitized;
        gen.ScreensJson = JsonSerializer.Serialize(new List<PrototypeScreenItem>
        {
            new()
            {
                Key = "main",
                Title = "主界面",
                Description = analysis,
                Status = "completed",
                FullDocument = sanitized,
                Html = html,
                Css = css
            }
        }, JsonOptions);
        gen.Status = PrototypeGenerationStatus.Completed;
        gen.Progress = 1;
        gen.CurrentStep = "completed";
        gen.CompletedAt = DateTime.UtcNow;
        await _store.UpdateGenerationAsync(gen);

        project.Status = PrototypeProjectStatus.Ready;
        project.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateProjectAsync(project);

        await EmitAsync(userId, gen.Id, "done", "原型生成完成", ct);
        var detail = await GetGenerationAsync(userId, gen.Id, ct);
        if (detail is not null)
            await _notifier.NotifyCompletedAsync(userId, detail, ct);
    }

    private async Task FailAsync(
        Guid userId, PrototypeProjectEntity project, PrototypeGenerationEntity gen, string message, CancellationToken ct)
    {
        _logger.LogWarning("Prototype generation {Id} failed: {Message}", gen.Id, message);
        MarkRunningScreensFailed(gen, message);
        gen.Status = PrototypeGenerationStatus.Failed;
        gen.ErrorMessage = message;
        gen.CurrentStep = "failed";
        gen.CompletedAt = DateTime.UtcNow;
        await _store.UpdateGenerationAsync(gen);

        project.Status = PrototypeProjectStatus.Failed;
        project.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateProjectAsync(project);

        await EmitAsync(userId, gen.Id, "error", message, ct);
        await _notifier.NotifyFailedAsync(userId, gen.Id, message, ct);
    }

    private async Task EmitAsync(
        Guid userId,
        Guid generationId,
        string kind,
        string message,
        CancellationToken ct,
        bool persistChunk = true,
        string? payloadJson = null)
    {
        PrototypeEventEntity? entity = null;
        if (kind != "chunk" || persistChunk)
        {
            entity = new PrototypeEventEntity
            {
                Id = Guid.NewGuid(),
                GenerationId = generationId,
                Kind = kind,
                Message = message.Length > 4000 ? message[..4000] : message,
                PayloadJson = payloadJson,
                CreatedAt = DateTime.UtcNow
            };
            await _store.AddEventAsync(entity);
        }

        var item = new PrototypeEventItem(
            entity?.Id ?? Guid.NewGuid(),
            kind,
            message,
            payloadJson,
            DateTime.UtcNow);
        await _notifier.NotifyEventAsync(userId, generationId, item, ct);
    }

    private static string FormatSkillBlock(string? skillContent)
    {
        if (string.IsNullOrWhiteSpace(skillContent)) return "";
        return $"""

【SKILL】
{skillContent.Trim()}

""";
    }

    private static string BuildPlanPrompt(string idea, string? skillContent = null)
    {
        const string jsonShape = """
{
  "appName": "应用名",
  "summary": "一句话总结",
  "pages": [
    { "key": "home", "title": "首页", "description": "页面职责与主要模块", "flowsTo": ["search","cart"] }
  ],
  "questions": [
    { "id": "q1", "prompt": "需要向用户确认的问题？", "options": ["选项A","选项B"] }
  ]
}
""";
        return
            """
你是资深产品设计师。用户描述了一个 App/产品想法，请规划一套移动端 UI 页面清单（iPhone 竖屏）。
"""
            + FormatSkillBlock(skillContent)
            + """
输出要求：
1) 简短中文解析说明，放在 <<<ANALYSIS>>> 与 <<<END_ANALYSIS>>> 之间。
2) 仅输出一个 JSON，放在 <<<PLAN>>> 与 <<<END_PLAN>>> 之间，不要 Markdown 代码围栏。JSON 结构：
"""
            + jsonShape
            + """
规则：
- pages 建议 4~8 个，覆盖核心路径；key 用英文短横线或驼峰
- questions 0~3 个，用于风格/功能取舍；不要问废话
- 不要输出 HTML
- 若 SKILL 有视觉/结构要求，规划时遵循

用户想法：
"""
            + idea.Trim();
    }

    private static string BuildScreenPrompt(
        string idea,
        PrototypePlanDocument plan,
        PrototypeScreenItem screen,
        IReadOnlyList<PrototypeScreenItem> all,
        string? skillContent = null) =>
        $"""
你是资深移动端 UI 设计师与前端工程师。请为「{plan.AppName ?? "App"}」生成单个 iPhone 15 竖屏页面的完整 HTML。
{FormatSkillBlock(skillContent)}应用想法：{idea}
整套页面：{string.Join("、", all.Select(p => $"{p.Title}({p.Key})"))}
当前页面：{screen.Title}（{screen.Key}）
页面说明：{screen.Description}
用户补充：{plan.ExtraNote ?? "无"}
问答结论：{FormatAnswers(plan)}

输出：
1) 一句说明放在 <<<ANALYSIS>>> 与 <<<END_ANALYSIS>>> 之间。
2) 完整 HTML 文档放在 <<<HTML>>> 与 <<<END_HTML>>> 之间。

硬性要求：
- 仅输出当前这一个页面的 UI，禁止输出解析长文、Markdown、其它页面
- body 内只能有一个根容器（class 用 screen 或 app），不要并列放说明文字
- 不要再包一层手机外框（禁止 phone-frame / device 壳、模拟刘海、外阴影机身）；预览区已有真机框
- 根容器直接铺满 393×852；CSS 写在 <style>；禁止外链/CDN/script/on*
- 不要 HTML 注释当作可见文案；不要 ### 标题
- 视觉现代简洁，可含底部 Tab（若该页属于主导航）
- 严格遵循上方【SKILL】中的视觉与输出约束
""";

    private static string BuildSinglePrompt(string idea, string? skillContent = null) =>
        $"""
你是资深产品设计师与前端工程师。根据用户想法生成一个 iPhone 15 竖屏单页 HTML。
{FormatSkillBlock(skillContent)}输出：
1) 简短解析说明放在 <<<ANALYSIS>>> 与 <<<END_ANALYSIS>>> 之间。
2) 完整 HTML 放在 <<<HTML>>> 与 <<<END_HTML>>> 之间。
要求：
- body 内只有 UI 根容器（.screen / .app），不要把解析说明写进 HTML
- 不要手机外框（phone-frame / 刘海 / 机身阴影）；内容直接铺满 393×852
- CSS 在 <style>；禁止外链/script/on*/Markdown
- 不要使用 Markdown 代码围栏
- 严格遵循上方【SKILL】中的视觉与输出约束

用户想法：
{idea.Trim()}
""";

    private static string FormatAnswers(PrototypePlanDocument plan)
    {
        if (plan.Questions is null || plan.Questions.Count == 0) return "无";
        return string.Join("；", plan.Questions
            .Where(q => !string.IsNullOrWhiteSpace(q.Answer))
            .Select(q => $"{q.Prompt} → {q.Answer}"));
    }

    private static string BuildAnalysisFromPlan(PrototypePlanDocument plan)
    {
        var sb = new StringBuilder();
        sb.AppendLine(plan.Summary ?? plan.AppName ?? "页面规划");
        foreach (var p in plan.Pages)
            sb.AppendLine($"· {p.Title}：{p.Description}");
        return sb.ToString().Trim();
    }

    private static List<PrototypeScreenItem> BuildPendingScreens(string? planJson)
    {
        var plan = JsonSerializer.Deserialize<PrototypePlanDocument>(planJson ?? "{}", JsonOptions)
                   ?? new PrototypePlanDocument();
        return BuildPendingScreensFromPlan(plan);
    }

    private static PrototypePlanDocument ParsePlanOutput(string raw, string idea)
    {
        var analysis = ExtractBlock(raw, "ANALYSIS", "END_ANALYSIS");
        var planText = ExtractBlock(raw, "PLAN", "END_PLAN") ?? ExtractJsonObject(raw);
        PrototypePlanDocument? plan = null;
        if (!string.IsNullOrWhiteSpace(planText))
        {
            try
            {
                plan = JsonSerializer.Deserialize<PrototypePlanDocument>(planText, JsonOptions);
            }
            catch
            {
                /* fallback below */
            }
        }

        plan ??= new PrototypePlanDocument
        {
            AppName = idea.Length > 12 ? idea[..12] : idea,
            Summary = analysis ?? "已根据想法规划页面",
            Pages =
            [
                new PrototypePlanPage { Key = "home", Title = "首页", Description = "主入口" },
                new PrototypePlanPage { Key = "list", Title = "列表", Description = "内容列表" },
                new PrototypePlanPage { Key = "detail", Title = "详情", Description = "详情页" },
                new PrototypePlanPage { Key = "profile", Title = "我的", Description = "个人中心" }
            ]
        };

        if (plan.Pages.Count == 0)
        {
            plan.Pages =
            [
                new PrototypePlanPage { Key = "home", Title = "首页", Description = "主入口" }
            ];
        }

        if (string.IsNullOrWhiteSpace(plan.Summary) && !string.IsNullOrWhiteSpace(analysis))
            plan.Summary = analysis;

        plan.Questions ??= [];
        return plan;
    }

    private static string? ExtractJsonObject(string raw)
    {
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        return raw[start..(end + 1)];
    }

    internal static (string Analysis, string Document) ParseModelOutput(string raw)
    {
        var analysis = ExtractBlock(raw, "ANALYSIS", "END_ANALYSIS");
        var html = ExtractBlock(raw, "HTML", "END_HTML");
        if (string.IsNullOrWhiteSpace(html))
        {
            var idx = raw.IndexOf("<!DOCTYPE", StringComparison.OrdinalIgnoreCase);
            if (idx < 0) idx = raw.IndexOf("<html", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                var end = raw.LastIndexOf("</html>", StringComparison.OrdinalIgnoreCase);
                html = end > idx ? raw[idx..(end + 7)] : raw[idx..];
                if (end > idx)
                {
                    var trailing = raw[(end + 7)..].Trim();
                    trailing = Regex.Replace(trailing, @"^```[\w]*\s*", "", RegexOptions.IgnoreCase);
                    trailing = Regex.Replace(trailing, @"```\s*$", "").Trim();
                    if (!string.IsNullOrWhiteSpace(trailing) &&
                        (trailing.Contains("界面设计解析", StringComparison.Ordinal) ||
                         trailing.Contains("###", StringComparison.Ordinal) ||
                         trailing.Length > 40))
                    {
                        analysis = string.IsNullOrWhiteSpace(analysis)
                            ? trailing
                            : analysis.Trim() + "\n\n" + trailing;
                    }
                }
            }
            else
            {
                html = WrapMinimalHtml(StripMarkdownNoise(raw));
            }
        }
        else
        {
            // <<<HTML>>> 块之后若还有解析文案，并入 Analysis
            var htmlMarkerEnd = raw.IndexOf("<<<END_HTML>>>", StringComparison.OrdinalIgnoreCase);
            if (htmlMarkerEnd >= 0)
            {
                var trailing = raw[(htmlMarkerEnd + "<<<END_HTML>>>".Length)..].Trim();
                if (!string.IsNullOrWhiteSpace(trailing) && trailing.Length > 20)
                {
                    analysis = string.IsNullOrWhiteSpace(analysis)
                        ? trailing
                        : analysis.Trim() + "\n\n" + trailing;
                }
            }
        }

        html = StripLeadingMarkdown(html!);
        // 再从 HTML 内剥离「### 界面设计解析」段
        var (cleanHtml, embeddedDesc) = StripTrailingDesignNotes(html);
        if (!string.IsNullOrWhiteSpace(embeddedDesc))
        {
            analysis = string.IsNullOrWhiteSpace(analysis)
                ? embeddedDesc
                : analysis!.Trim() + "\n\n" + embeddedDesc;
        }

        return ((analysis ?? "已根据想法生成界面原型。").Trim(), cleanHtml.Trim());
    }

    private static (string Html, string? Description) StripTrailingDesignNotes(string html)
    {
        var patterns = new[]
        {
            @"(?:^|\n)\s*#{1,6}\s*界面设计解析[\s\S]*$",
            @"(?:^|\n)\s*#{1,6}\s*设计解析[\s\S]*$",
            @"(?:^|\n)\s*#{1,6}\s*解析说明[\s\S]*$"
        };
        foreach (var pattern in patterns)
        {
            var m = Regex.Match(html, pattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);
            if (!m.Success) continue;
            var desc = m.Value.Trim();
            var cut = html[..m.Index].Trim();
            if (cut.Contains("<body", StringComparison.OrdinalIgnoreCase) &&
                !cut.Contains("</body>", StringComparison.OrdinalIgnoreCase))
                cut += "</body>";
            if (cut.Contains("<html", StringComparison.OrdinalIgnoreCase) &&
                !cut.Contains("</html>", StringComparison.OrdinalIgnoreCase))
                cut += "</html>";
            return (cut, desc);
        }

        return (html, null);
    }

    private static string StripLeadingMarkdown(string html)
    {
        var idx = html.IndexOf("<!DOCTYPE", StringComparison.OrdinalIgnoreCase);
        if (idx < 0) idx = html.IndexOf("<html", StringComparison.OrdinalIgnoreCase);
        if (idx > 0) return html[idx..];
        return html;
    }

    private static string StripMarkdownNoise(string text) =>
        Regex.Replace(text, @"^#+\s.*$", "", RegexOptions.Multiline).Trim();

    private static string? ExtractBlock(string raw, string start, string end)
    {
        var s = $"<<<{start}>>>";
        var e = $"<<<{end}>>>";
        var i = raw.IndexOf(s, StringComparison.OrdinalIgnoreCase);
        if (i < 0) return null;
        i += s.Length;
        var j = raw.IndexOf(e, i, StringComparison.OrdinalIgnoreCase);
        if (j < 0) return raw[i..].Trim();
        return raw[i..j].Trim();
    }

    private static string WrapMinimalHtml(string body) =>
        $"<!DOCTYPE html><html><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=393, initial-scale=1\"><title>Prototype</title></head><body>{System.Net.WebUtility.HtmlEncode(body)}</body></html>";

    internal static string SanitizeHtmlDocument(string html)
    {
        var cleaned = Regex.Replace(html, @"<script[\s\S]*?</script>", "", RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"\son\w+\s*=\s*(""[^""]*""|'[^']*'|[^\s>]+)", "", RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"javascript:", "", RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(
            cleaned,
            @"<link[^>]+href\s*=\s*[""']https?://[^""']+[""'][^>]*>",
            "",
            RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"<!--[\s\S]*?-->", "", RegexOptions.IgnoreCase);
        if (!cleaned.Contains("<html", StringComparison.OrdinalIgnoreCase))
        {
            cleaned =
                $"<!DOCTYPE html><html><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=393, initial-scale=1\"></head><body>{cleaned}</body></html>";
        }

        return cleaned;
    }

    /// <summary>
    /// 只保留主 UI 根节点，去掉解析说明等串入 body 的旁路内容，并规范为手机视口文档。
    /// </summary>
    internal static string NormalizeMobileDocument(string document)
    {
        var cssParts = new List<string>();
        var working = Regex.Replace(document, @"<style[^>]*>([\s\S]*?)</style>", m =>
        {
            cssParts.Add(m.Groups[1].Value);
            return "";
        }, RegexOptions.IgnoreCase);

        var bodyMatch = Regex.Match(working, @"<body[^>]*>([\s\S]*?)</body>", RegexOptions.IgnoreCase);
        var body = bodyMatch.Success ? bodyMatch.Groups[1].Value : working;

        // 去掉明显的 Markdown/解析块与 HTML 注释
        body = Regex.Replace(body, @"<!--[\s\S]*?-->", "", RegexOptions.IgnoreCase);
        body = Regex.Replace(body, @"<(h[1-6]|p|div|section|article)[^>]*>\s*#{1,6}[\s\S]*?</\1>", "",
            RegexOptions.IgnoreCase);
        body = RemoveMarkedSideBlocks(body);
        body = RemoveVerticalAnnotationNodes(body);

        var root = ExtractPrimaryUiRoot(body);
        var css = string.Join("\n", cssParts);
        css += """

html, body {
  margin: 0 !important;
  padding: 0 !important;
  width: 100% !important;
  height: 100% !important;
  min-height: 100% !important;
  display: block !important;
  overflow-x: hidden !important;
  background: #f5f5f5;
  font-family: -apple-system, BlinkMacSystemFont, "PingFang SC", "Helvetica Neue", sans-serif;
}
/* 预览已有外层 iPhone 机框：去掉模型自带的嵌套手机壳 */
body > .screen, body > .app, body > .phone-frame, body > #app,
body > .app-screen, body > .device, body > .device-frame {
  width: 100% !important;
  max-width: 100% !important;
  min-height: 100% !important;
  height: auto !important;
  margin: 0 !important;
  border: none !important;
  border-radius: 0 !important;
  box-shadow: none !important;
  transform: none !important;
  box-sizing: border-box !important;
  overflow: visible !important;
}
""";

        return $"""
<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=393, initial-scale=1, maximum-scale=1, user-scalable=no">
<title>UI Prototype</title>
<style>
{css}
</style>
</head>
<body>
{root}
</body>
</html>
""";
    }

    private static string ExtractPrimaryUiRoot(string body)
    {
        // 用「开标签定位 + 平衡闭合」提取，避免 [\s\S]*?</div> 在嵌套 div 处截断导致空白预览
        var openPatterns = new[]
        {
            @"<(div|main|section)\b(?=[^>]*\bclass\s*=\s*[""'][^""']*\b(?:phone-frame|app-screen|screen|app)\b[^""']*[""'])[^>]*>",
            @"<div\b(?=[^>]*\bid\s*=\s*[""']app[""'])[^>]*>"
        };
        foreach (var pattern in openPatterns)
        {
            var m = Regex.Match(body, pattern, RegexOptions.IgnoreCase);
            if (!m.Success) continue;
            var extracted = ExtractBalancedHtmlElement(body, m.Index);
            if (!string.IsNullOrWhiteSpace(extracted) && !LooksLikeProseBlock(extracted))
                return extracted;
        }

        var trimmed = body.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return """<div class="screen"><p style="padding:24px;color:#666">空页面</p></div>""";

        // 多个顶级块：按平衡标签拆分，取最大 UI 块
        var parts = new List<string>();
        var scan = 0;
        while (scan < trimmed.Length)
        {
            var next = Regex.Match(trimmed[scan..], @"<(div|main|section|header)\b[^>]*>", RegexOptions.IgnoreCase);
            if (!next.Success) break;
            var abs = scan + next.Index;
            var el = ExtractBalancedHtmlElement(trimmed, abs);
            if (!string.IsNullOrWhiteSpace(el))
            {
                parts.Add(el);
                scan = abs + el.Length;
            }
            else
            {
                scan = abs + next.Length;
            }
        }

        var best = parts
            .Where(v => !LooksLikeProseBlock(v))
            .OrderByDescending(v => v.Length)
            .FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(best))
            return best.Contains("class=", StringComparison.OrdinalIgnoreCase)
                ? best
                : $"<div class=\"screen\">{best}</div>";

        return $"<div class=\"screen\">{trimmed}</div>";
    }

    /// <summary>
    /// 从 startIndex（指向开标签 &lt;）提取配对闭合的完整元素，正确处理同名嵌套标签。
    /// </summary>
    private static string? ExtractBalancedHtmlElement(string html, int startIndex)
    {
        if (startIndex < 0 || startIndex >= html.Length || html[startIndex] != '<')
            return null;

        var open = Regex.Match(html[startIndex..], @"^<([a-zA-Z][\w:-]*)\b([^>]*)>");
        if (!open.Success) return null;

        var tag = open.Groups[1].Value;
        var openTag = open.Value;
        // 自闭合
        if (openTag.TrimEnd().EndsWith("/>", StringComparison.Ordinal) ||
            Regex.IsMatch(open.Groups[2].Value, @"/\s*$"))
            return openTag;

        var depth = 1;
        var pos = startIndex + openTag.Length;
        var openRe = new Regex($"<{Regex.Escape(tag)}\\b[^>]*>", RegexOptions.IgnoreCase);
        var closeRe = new Regex($"</{Regex.Escape(tag)}\\s*>", RegexOptions.IgnoreCase);

        while (pos < html.Length && depth > 0)
        {
            var nextOpen = openRe.Match(html, pos);
            var nextClose = closeRe.Match(html, pos);
            if (!nextClose.Success)
                return html[startIndex..].TrimEnd();

            if (nextOpen.Success && nextOpen.Index < nextClose.Index)
            {
                var ot = nextOpen.Value;
                if (ot.TrimEnd().EndsWith("/>", StringComparison.Ordinal))
                {
                    pos = nextOpen.Index + nextOpen.Length;
                    continue;
                }

                depth++;
                pos = nextOpen.Index + nextOpen.Length;
            }
            else
            {
                depth--;
                pos = nextClose.Index + nextClose.Length;
                if (depth == 0)
                    return html[startIndex..pos];
            }
        }

        return html[startIndex..].TrimEnd();
    }

    private static string RemoveMarkedSideBlocks(string body)
    {
        // 仅移除明确的标注/说明容器；用词边界，避免误伤 product-desc / catalog 等 UI class
        var openRe = new Regex(
            @"<div\b(?=[^>]*\bclass\s*=\s*[""'][^""']*\b(?:analysis|markdown|readme|annotation|annotate|label-col|desc-col|doc-note)\b[^""']*[""'])[^>]*>",
            RegexOptions.IgnoreCase);
        while (true)
        {
            var m = openRe.Match(body);
            if (!m.Success) break;
            var el = ExtractBalancedHtmlElement(body, m.Index);
            if (string.IsNullOrEmpty(el)) break;
            body = body.Remove(m.Index, el.Length);
        }

        return body;
    }

    private static string RemoveVerticalAnnotationNodes(string body)
    {
        var openRe = new Regex(
            @"<(div|aside|span|p)\b(?=[^>]*style\s*=\s*[""'][^""']*writing-mode\s*:\s*vertical[^""']*[""'])[^>]*>",
            RegexOptions.IgnoreCase);
        while (true)
        {
            var m = openRe.Match(body);
            if (!m.Success) break;
            var el = ExtractBalancedHtmlElement(body, m.Index);
            if (string.IsNullOrEmpty(el)) break;
            body = body.Remove(m.Index, el.Length);
        }

        return body;
    }

    private static bool LooksLikeProseBlock(string html)
    {
        var text = Regex.Replace(html, "<[^>]+>", " ");
        text = System.Net.WebUtility.HtmlDecode(text);
        if (text.Contains("###") || text.Contains("界面设计解析") || text.Contains("信息架构"))
            return true;
        var tagCount = Regex.Matches(html, @"<\w+").Count;
        return tagCount < 4 && text.Length > 80;
    }

    private static (string Html, string Css) SplitHtmlCss(string document)
    {
        var cssParts = new List<string>();
        var html = Regex.Replace(document, @"<style[^>]*>([\s\S]*?)</style>", m =>
        {
            cssParts.Add(m.Groups[1].Value);
            return "";
        }, RegexOptions.IgnoreCase);

        var bodyMatch = Regex.Match(html, @"<body[^>]*>([\s\S]*?)</body>", RegexOptions.IgnoreCase);
        var body = bodyMatch.Success ? bodyMatch.Groups[1].Value.Trim() : html;
        return (body, string.Join("\n\n", cssParts).Trim());
    }

    private static PrototypeProjectDetail MapProject(
        PrototypeProjectEntity p, IReadOnlyList<PrototypeGenerationEntity> gens) =>
        new(
            p.Id,
            p.Title,
            p.Idea,
            p.Status,
            gens.Select(MapGenerationSummary).ToList(),
            p.CreatedAt,
            p.UpdatedAt);

    private static PrototypeGenerationSummary MapGenerationSummary(PrototypeGenerationEntity g) =>
        new(g.Id, g.ProjectId, g.Status, g.Progress, g.CurrentStep, g.ModelName, g.ErrorMessage, g.Mode, g.CreatedAt, g.CompletedAt);

    private static PrototypeGenerationDetail MapGenerationDetail(
        PrototypeGenerationEntity g, IReadOnlyList<PrototypeEventEntity> events) =>
        new(
            g.Id,
            g.ProjectId,
            g.IdeaSnapshot,
            g.Status,
            g.Progress,
            g.CurrentStep,
            g.AnalysisText,
            g.Html,
            g.Css,
            g.FullDocument,
            g.PlanJson,
            g.ScreensJson,
            g.Mode,
            g.ErrorMessage,
            g.ModelName,
            events.Select(e => new PrototypeEventItem(e.Id, e.Kind, e.Message, e.PayloadJson, e.CreatedAt)).ToList(),
            g.CreatedAt,
            g.CompletedAt);
}

internal sealed class PrototypePlanDocument
{
    public string? AppName { get; set; }
    public string? Summary { get; set; }
    public List<PrototypePlanPage> Pages { get; set; } = [];
    public List<PrototypePlanQuestion> Questions { get; set; } = [];
    public string? ExtraNote { get; set; }
}

internal sealed class PrototypePlanPage
{
    public string Key { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public List<string>? FlowsTo { get; set; }
}

internal sealed class PrototypePlanQuestion
{
    public string Id { get; set; } = "";
    public string Prompt { get; set; } = "";
    public List<string>? Options { get; set; }
    public string? Answer { get; set; }
}

internal sealed class PrototypeScreenItem
{
    public string Key { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "pending";
    public string? FullDocument { get; set; }
    public string? Html { get; set; }
    public string? Css { get; set; }
    public string? ErrorMessage { get; set; }
}
