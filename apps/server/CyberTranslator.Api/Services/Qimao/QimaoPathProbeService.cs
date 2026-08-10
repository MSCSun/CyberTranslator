using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Qimao;

public interface IQimaoPathProbeService
{
    Task<QimaoPathProbeResult> ProbeAsync(Guid userId, CancellationToken ct = default);
}

public sealed class QimaoPathProbeService : IQimaoPathProbeService
{
    private readonly IQimaoStore _store;
    private readonly IQimaoCredentialProtector _protector;
    private readonly QimaoAuthorClient _client;
    private readonly QimaoOptions _options;

    public QimaoPathProbeService(
        IQimaoStore store,
        IQimaoCredentialProtector protector,
        QimaoAuthorClient client,
        IOptions<QimaoOptions> options)
    {
        _store = store;
        _protector = protector;
        _client = client;
        _options = options.Value;
    }

    public async Task<QimaoPathProbeResult> ProbeAsync(Guid userId, CancellationToken ct = default)
    {
        var cred = await _store.GetCredentialAsync(userId);
        if (cred is null)
            return new QimaoPathProbeResult(false, [], "请先在写作配置中保存七猫 Cookie 与 CSRF Token。");

        if (cred.ExpiresAt.HasValue && cred.ExpiresAt.Value <= DateTime.UtcNow)
            return new QimaoPathProbeResult(false, [], "七猫凭证已过期，请重新抓包更新 Cookie。");

        var auth = new QimaoAuth(_protector.Decrypt(cred.EncryptedCookie), _protector.Decrypt(cred.EncryptedCsrfToken));
        var results = new List<QimaoPathProbeItem>();

        await ProbeGetAsync(auth, "account", _options.AccountInfoPath, results, true, ct);
        await ProbeGetAsync(auth, "book_list", _options.BookListPath, results, true, ct);
        await ProbePostAsync(auth, "new_draft", _options.NewDraftPath, results, true, ct);
        await ProbePostAsync(auth, "save_draft", _options.SaveDraftPath, results, true, ct);
        await ProbeGetAsync(auth, "short_list", _options.ShortStoryListPath, results, true, ct);
        await ProbePostAsync(auth, "short_create", _options.ShortStoryCreatePath, results, true, ct);
        await ProbePostAsync(auth, "short_save", _options.ShortStorySavePath, results, true, ct);

        return new QimaoPathProbeResult(true, results, BuildHint(results));
    }

    private async Task ProbeGetAsync(
        QimaoAuth auth, string operation, string path, List<QimaoPathProbeItem> results, bool isConfigured, CancellationToken ct)
    {
        try
        {
            await _client.GetAsync(auth, path, new() { ["page_index"] = "0", ["page_count"] = "5" }, ct);
            results.Add(new QimaoPathProbeItem(operation, path, "ok", 0, "接口返回成功", isConfigured));
        }
        catch (QimaoApiException ex)
        {
            results.Add(new QimaoPathProbeItem(operation, path, Classify(ex), ex.Code, ex.Message, isConfigured));
        }
        catch (Exception ex)
        {
            results.Add(new QimaoPathProbeItem(operation, path, "not_found", null, ex.Message, isConfigured));
        }
    }

    private async Task ProbePostAsync(
        QimaoAuth auth, string operation, string path, List<QimaoPathProbeItem> results, bool isConfigured, CancellationToken ct)
    {
        try
        {
            await _client.PostAsync(auth, path, new Dictionary<string, string>(), ct: ct);
            results.Add(new QimaoPathProbeItem(operation, path, "ok", 0, "POST 返回成功", isConfigured));
        }
        catch (QimaoApiException ex)
        {
            var msg = ex.Code == -2 ? "路径可达（参数有误，符合预期探测）" : ex.Message;
            results.Add(new QimaoPathProbeItem(operation, path, Classify(ex), ex.Code, msg, isConfigured));
        }
        catch (Exception ex)
        {
            results.Add(new QimaoPathProbeItem(operation, path, "not_found", null, ex.Message, isConfigured));
        }
    }

    private static string Classify(QimaoApiException ex)
    {
        if (ex.Code == -2) return "reachable";
        if (ex.Message.Contains("登录", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("csrf", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("权限", StringComparison.OrdinalIgnoreCase))
            return "auth_error";
        return ex.Code != 0 ? "reachable" : "unknown";
    }

    private static string BuildHint(IReadOnlyList<QimaoPathProbeItem> results)
    {
        var lines = results
            .Where(r => r.Status is "ok" or "reachable")
            .Select(r => $"{r.Operation}: `{r.Path}`（{r.Status}）")
            .ToList();

        if (lines.Count == 0)
            return "未探测到可用路径。请按 docs/qimao-draft-capture.md 抓包后更新 appsettings.json → Qimao。";

        lines.Add("将 Path 写入 appsettings.json → Qimao 后重启 API。");
        return string.Join("\n", lines);
    }
}
