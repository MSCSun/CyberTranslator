using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Fanqie;

public interface IFanqieShortStoryProbeService
{
    Task<FanqieShortStoryProbeResult> ProbeAsync(Guid userId, CancellationToken ct = default);
}

public sealed class FanqieShortStoryProbeService : IFanqieShortStoryProbeService
{
    private static readonly string[] ListCandidates =
    [
        "/api/author/short_story/list/v0",
        "/api/author/story/story_list/v0",
        "/api/author/story/list/v0",
        "/api/author/forum/post_list/v0",
        "/api/author/post/post_list/v0",
        "/api/author/short_story/book_list/v0"
    ];

    private static readonly string[] CreateCandidates =
    [
        "/api/author/short_article/new/v0/",
        "/api/author/short_story/create/v0/",
        "/api/author/story/create/v0/",
        "/api/author/forum/create/v0/",
        "/api/author/post/create/v0/"
    ];

    private static readonly string[] SaveCandidates =
    [
        "/api/author/short_article/cover/v0/",
        "/api/author/article/cover_article/v0/",
        "/api/author/short_story/save/v0/",
        "/api/author/short_story/cover/v0/",
        "/api/author/story/save/v0/",
        "/api/author/forum/save/v0/",
        "/api/author/post/save/v0/"
    ];

    private static readonly string[] PublishCandidates =
    [
        "/api/author/publish_article/v0/",
        "/api/author/short_story/publish/v0/",
        "/api/author/story/publish/v0/",
        "/api/author/forum/publish/v0/",
        "/api/author/post/publish/v0/"
    ];

    private readonly IFanqieStore _store;
    private readonly IFanqieCredentialProtector _protector;
    private readonly FanqieAuthorClient _client;
    private readonly FanqieOptions _options;

    public FanqieShortStoryProbeService(
        IFanqieStore store,
        IFanqieCredentialProtector protector,
        FanqieAuthorClient client,
        IOptions<FanqieOptions> options)
    {
        _store = store;
        _protector = protector;
        _client = client;
        _options = options.Value;
    }

    public async Task<FanqieShortStoryProbeResult> ProbeAsync(Guid userId, CancellationToken ct = default)
    {
        var cred = await _store.GetCredentialAsync(userId);
        if (cred is null)
        {
            return new FanqieShortStoryProbeResult(
                false,
                [],
                "请先在写作配置中保存番茄 Cookie 与 CSRF Token。");
        }

        if (cred.ExpiresAt.HasValue && cred.ExpiresAt.Value <= DateTime.UtcNow)
        {
            return new FanqieShortStoryProbeResult(
                false,
                [],
                "番茄凭证已过期，请重新抓包更新 Cookie。");
        }

        var auth = new FanqieAuth(_protector.Decrypt(cred.EncryptedCookie), _protector.Decrypt(cred.EncryptedCsrfToken));
        var results = new List<FanqieShortStoryPathProbeItem>();

        await ProbeGetPathsAsync(auth, "list", _options.ShortStoryListPath, ListCandidates, results, ct);
        await ProbePostPathsAsync(auth, "create", _options.ShortStoryCreatePath, CreateCandidates, results, ct);
        await ProbePostPathsAsync(auth, "save", _options.ShortStorySavePath, SaveCandidates, results, ct);
        await ProbePostPathsAsync(auth, "publish", _options.ShortStoryPublishPath, PublishCandidates, results, ct);

        var hint = BuildHint(results);
        return new FanqieShortStoryProbeResult(true, results, hint);
    }

    private async Task ProbeGetPathsAsync(
        FanqieAuth auth,
        string operation,
        string configuredPath,
        string[] candidates,
        List<FanqieShortStoryPathProbeItem> results,
        CancellationToken ct)
    {
        foreach (var path in UniquePaths(configuredPath, candidates))
        {
            results.Add(await ProbeGetAsync(auth, operation, path, path == configuredPath, ct));
        }
    }

    private async Task ProbePostPathsAsync(
        FanqieAuth auth,
        string operation,
        string configuredPath,
        string[] candidates,
        List<FanqieShortStoryPathProbeItem> results,
        CancellationToken ct)
    {
        foreach (var path in UniquePaths(configuredPath, candidates))
        {
            results.Add(await ProbePostAsync(auth, operation, path, path == configuredPath, ct));
        }
    }

    private static IEnumerable<string> UniquePaths(string configured, string[] candidates)
    {
        yield return configured;
        foreach (var c in candidates)
        {
            if (!string.Equals(c, configured, StringComparison.OrdinalIgnoreCase))
                yield return c;
        }
    }

    private async Task<FanqieShortStoryPathProbeItem> ProbeGetAsync(
        FanqieAuth auth, string operation, string path, bool isConfigured, CancellationToken ct)
    {
        try
        {
            await _client.GetAsync(auth, path, new()
            {
                ["page_index"] = "0",
                ["page_count"] = "5"
            }, ct);
            return new FanqieShortStoryPathProbeItem(operation, path, "ok", 0, "接口返回成功，可作为列表 Path", isConfigured);
        }
        catch (FanqieApiException ex)
        {
            var status = ClassifyApiError(ex);
            return new FanqieShortStoryPathProbeItem(operation, path, status, ex.Code, ex.Message, isConfigured);
        }
        catch (Exception ex)
        {
            return new FanqieShortStoryPathProbeItem(operation, path, "not_found", null, ex.Message, isConfigured);
        }
    }

    private async Task<FanqieShortStoryPathProbeItem> ProbePostAsync(
        FanqieAuth auth, string operation, string path, bool isConfigured, CancellationToken ct)
    {
        try
        {
            await _client.PostAsync(auth, path, new Dictionary<string, string>(), ct);
            return new FanqieShortStoryPathProbeItem(operation, path, "ok", 0, "POST 返回成功（请确认不会误创建数据）", isConfigured);
        }
        catch (FanqieApiException ex)
        {
            var status = ClassifyApiError(ex);
            var msg = ex.Code == -2
                ? "路径可达（参数有误，符合预期探测结果）"
                : ex.Message;
            return new FanqieShortStoryPathProbeItem(operation, path, status, ex.Code, msg, isConfigured);
        }
        catch (Exception ex)
        {
            return new FanqieShortStoryPathProbeItem(operation, path, "not_found", null, ex.Message, isConfigured);
        }
    }

    private static string ClassifyApiError(FanqieApiException ex)
    {
        if (ex.Code == -2) return "reachable";
        if (ex.Message.Contains("登录", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("csrf", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("权限", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("token", StringComparison.OrdinalIgnoreCase))
            return "auth_error";
        if (ex.Code != 0) return "reachable";
        return "unknown";
    }

    private static string BuildHint(IReadOnlyList<FanqieShortStoryPathProbeItem> results)
    {
        var lines = new List<string>();
        foreach (var op in new[] { "list", "create", "save", "publish" })
        {
            var best = results
                .Where(r => r.Operation == op && r.Status is "ok" or "reachable")
                .OrderByDescending(r => r.IsConfigured)
                .ThenByDescending(r => r.Status == "ok")
                .FirstOrDefault();
            if (best is not null)
            {
                lines.Add($"{op}: 建议使用 `{best.Path}`（{best.Status}）");
            }
            else
            {
                lines.Add($"{op}: 未探测到可用路径，请按 docs/fanqie-short-story-capture.md 抓包后手动配置");
            }
        }

        lines.Add("将路径写入 appsettings.json → Fanqie → ShortStory*Path 后重启 API。");
        lines.Add("dedicated 模式（ShortStoryPublishMode=dedicated）下存草稿走 short_article/cover，item_id 为 publish-short 编辑页 URL 中的 ID。");
        lines.Add("article 模式走 new_article → cover_article → publish_article。");
        return string.Join("\n", lines);
    }
}
