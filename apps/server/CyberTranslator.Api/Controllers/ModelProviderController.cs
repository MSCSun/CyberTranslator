using CyberTranslator.Core.Llm;
using CyberTranslator.Infrastructure.Abstractions;
using System.Security.Claims;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

/// <summary>
/// 模型供应商配置管理 API。按用途（翻译 / 写作）独立配置，变更后即时生效。
/// </summary>
[ApiController]
[Authorize]
[Route("api/model-providers")]
public sealed class ModelProviderController : ControllerBase
{
    private readonly IModelProviderStore _store;
    private readonly ModelRouter _router;

    public ModelProviderController(IModelProviderStore store, ModelRouter router)
    {
        _store = store;
        _router = router;
    }

    /// <summary>获取当前用户的供应商配置，可按用途筛选</summary>
    [HttpGet]
    public async Task<ActionResult<List<ProviderItem>>> List([FromQuery] string? purpose, CancellationToken ct)
    {
        var providers = await _store.GetByUserAsync(GetUserId(), purpose, ct);
        return Ok(providers.Select(Map).ToList());
    }

    /// <summary>获取指定用途当前生效的模型配置</summary>
    [HttpGet("active")]
    public async Task<ActionResult<ActiveProviderItem>> GetActive([FromQuery] string purpose, CancellationToken ct)
    {
        if (!ModelPurpose.IsValid(purpose))
        {
            return BadRequest(new { message = "无效的用途参数。" });
        }

        var resolved = await _router.ResolveWithInfoAsync(GetUserId(), purpose, ct);
        return Ok(new ActiveProviderItem(
            resolved.Purpose,
            resolved.ProviderName,
            resolved.ModelName,
            resolved.IsRemote,
            ModelPurpose.All.First(x => x.Code == resolved.Purpose).Label));
    }

    /// <summary>获取所有用途选项</summary>
    [HttpGet("purposes")]
    public ActionResult<IReadOnlyList<PurposeItem>> ListPurposes()
    {
        return Ok(ModelPurpose.All
            .Select(x => new PurposeItem(x.Code, x.Label, x.Description))
            .ToList());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProviderItem>> Get(Guid id, CancellationToken ct)
    {
        var provider = await _store.GetByIdAsync(id, ct);
        if (provider is null) return NotFound();
        if (provider.UserId != GetUserId()) return Forbid();
        return Ok(Map(provider));
    }

    [HttpPost]
    public async Task<ActionResult<ProviderItem>> Create([FromBody] CreateProviderRequest request, CancellationToken ct)
    {
        if (!ModelPurpose.IsValid(request.Purpose))
        {
            return BadRequest(new { message = "无效的用途。" });
        }

        var entity = new ModelProviderEntity
        {
            UserId = GetUserId(),
            ProviderName = request.ProviderName,
            ApiBaseUrl = request.ApiBaseUrl,
            ApiKey = request.ApiKey,
            ModelName = request.ModelName,
            Purpose = ModelPurpose.Normalize(request.Purpose),
            IsEnabled = request.IsEnabled,
            Priority = request.Priority,
            TimeoutSeconds = request.TimeoutSeconds > 0
                ? request.TimeoutSeconds
                : ModelPurpose.DefaultTimeoutSeconds(request.Purpose, request.EnableThinking),
            EnableThinking = request.EnableThinking,
            ReasoningEffort = request.ReasoningEffort
        };

        var created = await _store.CreateAsync(entity, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, Map(created));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ProviderItem>> Update(Guid id, [FromBody] UpdateProviderRequest request, CancellationToken ct)
    {
        var existing = await _store.GetByIdAsync(id, ct);
        if (existing is null) return NotFound();
        if (existing.UserId != GetUserId()) return Forbid();

        existing.ProviderName = request.ProviderName ?? existing.ProviderName;
        existing.ApiBaseUrl = request.ApiBaseUrl ?? existing.ApiBaseUrl;
        if (request.ApiKey is not null) existing.ApiKey = request.ApiKey;
        existing.ModelName = request.ModelName ?? existing.ModelName;
        if (request.Purpose is not null)
        {
            if (!ModelPurpose.IsValid(request.Purpose))
            {
                return BadRequest(new { message = "无效的用途。" });
            }
            existing.Purpose = ModelPurpose.Normalize(request.Purpose);
        }
        if (request.IsEnabled.HasValue) existing.IsEnabled = request.IsEnabled.Value;
        if (request.Priority.HasValue) existing.Priority = request.Priority.Value;
        if (request.TimeoutSeconds.HasValue) existing.TimeoutSeconds = request.TimeoutSeconds.Value;
        if (request.EnableThinking.HasValue) existing.EnableThinking = request.EnableThinking.Value;
        if (request.ReasoningEffort is not null) existing.ReasoningEffort = request.ReasoningEffort;

        var updated = await _store.UpdateAsync(existing, ct);
        _router.Invalidate(id);
        return Ok(Map(updated));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var existing = await _store.GetByIdAsync(id, ct);
        if (existing is null) return NotFound();
        if (existing.UserId != GetUserId()) return Forbid();

        await _store.DeleteAsync(id, ct);
        _router.Invalidate(id);
        return NoContent();
    }

    [HttpPost("test")]
    public async Task<ActionResult<TestResult>> TestConnection([FromBody] TestConnectionRequest request, CancellationToken ct)
    {
        try
        {
            using var client = new OpenAIChatClient(
                request.ApiBaseUrl,
                request.ApiKey,
                request.ModelName,
                30,
                request.EnableThinking,
                request.ReasoningEffort);

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var response = await client.SendAsync("请回复\"连接成功\"四个字。", jsonMode: false, ct);
            sw.Stop();

            return Ok(new TestResult(
                true,
                $"连接成功（{sw.ElapsedMilliseconds}ms）。模型回复：{response.Trim()}",
                sw.ElapsedMilliseconds));
        }
        catch (Exception ex)
        {
            return Ok(new TestResult(false, ex.Message, 0));
        }
    }

    /// <summary>当前用户 AI 调用日统计（热力图 + 汇总）</summary>
    [HttpGet("stats/daily-usage")]
    public async Task<ActionResult<AiDailyUsageStatsResult>> GetDailyUsage(
        [FromQuery] int days = 365,
        [FromQuery] string? purpose = null,
        CancellationToken ct = default)
    {
        days = Math.Clamp(days, 7, 366);
        var endDate = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        var startDate = endDate.AddDays(-(days - 1));
        var userId = GetUserId();

        var rows = await _store.GetDailyUsageAsync(userId, startDate, endDate, purpose, ct);
        var byDate = rows.ToDictionary(x => x.Date);
        var dayList = new List<AiDailyUsageStatItem>();
        for (var date = startDate; date <= endDate; date = date.AddDays(1))
        {
            if (byDate.TryGetValue(date, out var row))
            {
                dayList.Add(new AiDailyUsageStatItem(
                    date.ToString("yyyy-MM-dd"),
                    row.RequestCount,
                    row.TokensIn,
                    row.TokensOut,
                    row.SuccessCount,
                    row.FailCount));
            }
            else
            {
                dayList.Add(new AiDailyUsageStatItem(
                    date.ToString("yyyy-MM-dd"), 0, 0, 0, 0, 0));
            }
        }

        var purposeRows = await _store.GetPurposeUsageAsync(userId, startDate, endDate, ct);
        var today = dayList.LastOrDefault();
        var totalReq = dayList.Sum(d => d.RequestCount);
        var totalIn = dayList.Sum(d => d.TokensIn);
        var totalOut = dayList.Sum(d => d.TokensOut);

        return Ok(new AiDailyUsageStatsResult(
            dayList,
            totalReq,
            totalIn,
            totalOut,
            dayList.Count(d => d.RequestCount > 0),
            dayList.Count > 0 ? dayList.Max(d => d.RequestCount) : 0,
            today?.RequestCount ?? 0,
            (today?.TokensIn ?? 0) + (today?.TokensOut ?? 0),
            purposeRows.Select(p => new AiPurposeUsageItem(
                p.Purpose,
                ModelPurpose.All.Where(x => x.Code == p.Purpose).Select(x => x.Label).FirstOrDefault()
                    ?? p.Purpose,
                p.RequestCount,
                p.TokensIn,
                p.TokensOut)).ToList()));
    }

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
    }

    private static ProviderItem Map(ModelProviderEntity e) => new(
        e.Id,
        e.UserId,
        e.Purpose,
        e.ProviderName,
        e.ApiBaseUrl,
        e.ApiKey is { Length: > 0 } ? MaskKey(e.ApiKey) : null,
        e.ModelName,
        e.IsEnabled,
        e.Priority,
        e.MaxConcurrency,
        e.TimeoutSeconds,
        e.EnableThinking,
        e.ReasoningEffort,
        e.CreatedAt,
        e.UpdatedAt);

    private static string MaskKey(string key) =>
        key.Length <= 8 ? "****" : key[..4] + "****" + key[^4..];
}

public sealed record PurposeItem(string Code, string Label, string Description);

public sealed record ActiveProviderItem(
    string Purpose,
    string ProviderName,
    string ModelName,
    bool IsRemote,
    string PurposeLabel);

public sealed record ProviderItem(
    Guid Id,
    Guid UserId,
    string Purpose,
    string ProviderName,
    string ApiBaseUrl,
    string? ApiKeyMasked,
    string ModelName,
    bool IsEnabled,
    int Priority,
    int MaxConcurrency,
    int TimeoutSeconds,
    bool EnableThinking,
    string? ReasoningEffort,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record CreateProviderRequest(
    string ProviderName,
    string ApiBaseUrl,
    string? ApiKey,
    string ModelName,
    string Purpose = ModelPurpose.Writing,
    bool IsEnabled = true,
    int Priority = 0,
    int TimeoutSeconds = 600,
    bool EnableThinking = false,
    string? ReasoningEffort = null);

public sealed record UpdateProviderRequest(
    string? ProviderName,
    string? ApiBaseUrl,
    string? ApiKey,
    string? ModelName,
    string? Purpose,
    bool? IsEnabled,
    int? Priority,
    int? TimeoutSeconds,
    bool? EnableThinking,
    string? ReasoningEffort);

public sealed record TestConnectionRequest(
    string ApiBaseUrl,
    string ApiKey,
    string ModelName,
    bool EnableThinking = false,
    string? ReasoningEffort = null);

public sealed record TestResult(
    bool Success,
    string Message,
    long DurationMs);

public sealed record AiDailyUsageStatItem(
    string Date,
    int RequestCount,
    int TokensIn,
    int TokensOut,
    int SuccessCount,
    int FailCount);

public sealed record AiPurposeUsageItem(
    string Purpose,
    string PurposeLabel,
    int RequestCount,
    int TokensIn,
    int TokensOut);

public sealed record AiDailyUsageStatsResult(
    IReadOnlyList<AiDailyUsageStatItem> Days,
    int TotalRequests,
    int TotalTokensIn,
    int TotalTokensOut,
    int ActiveDays,
    int MaxDailyRequests,
    int TodayRequests,
    int TodayTokens,
    IReadOnlyList<AiPurposeUsageItem> ByPurpose);
