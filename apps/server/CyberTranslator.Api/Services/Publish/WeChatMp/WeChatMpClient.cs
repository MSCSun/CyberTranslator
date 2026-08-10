using System.Net;
using System.Text;
using System.Text.Json;
using CyberTranslator.Infrastructure.Persistence;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Api.Services.Fanqie;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Publish.WeChatMp;

public sealed class WeChatMpClient
{
    private readonly HttpClient _http;
    private readonly IPublishPlatformStore _store;
    private readonly IFanqieCredentialProtector _protector;
    private readonly IMemoryCache _cache;
    private readonly WeChatMpOptions _options;

    public WeChatMpClient(
        HttpClient http,
        IPublishPlatformStore store,
        IFanqieCredentialProtector protector,
        IMemoryCache cache,
        IOptions<WeChatMpOptions> options)
    {
        _http = http;
        _store = store;
        _protector = protector;
        _cache = cache;
        _options = options.Value;
    }

    public async Task<string> GetAccessTokenAsync(Guid userId, CancellationToken ct)
    {
        var cacheKey = $"wechat_mp_token:{userId}";
        if (_cache.TryGetValue(cacheKey, out string? cached) && !string.IsNullOrEmpty(cached))
            return cached;

        var cred = await _store.GetCredentialAsync(userId, PublishPlatformService.PlatformWeChat)
            ?? throw new InvalidOperationException("请先在写作配置中保存公众号 AppId 与 AppSecret。");
        var secrets = JsonSerializer.Deserialize<WeChatSecrets>(_protector.Decrypt(cred.EncryptedSecretsJson))
            ?? throw new InvalidOperationException("公众号凭证无效。");

        var url = $"{_options.ApiBaseUrl}/cgi-bin/token?grant_type=client_credential&appid={WebUtility.UrlEncode(secrets.AppId)}&secret={WebUtility.UrlEncode(secrets.AppSecret)}";
        using var response = await _http.GetAsync(url, ct);
        var json = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("errcode", out var err) && err.GetInt32() != 0)
        {
            var msg = doc.RootElement.TryGetProperty("errmsg", out var m) ? m.GetString() : json;
            throw new InvalidOperationException($"获取 access_token 失败：{msg}");
        }

        var token = doc.RootElement.GetProperty("access_token").GetString()
            ?? throw new InvalidOperationException("access_token 为空。");
        var expiresIn = doc.RootElement.TryGetProperty("expires_in", out var exp) ? exp.GetInt32() : 7200;
        _cache.Set(cacheKey, token, TimeSpan.FromSeconds(Math.Max(60, expiresIn - 120)));
        return token;
    }

    public async Task<string> CreateDraftAsync(
        Guid userId, string title, string author, string digest, string htmlContent, CancellationToken ct)
    {
        var token = await GetAccessTokenAsync(userId, ct);
        var body = new
        {
            articles = new[]
            {
                new
                {
                    title,
                    author,
                    digest,
                    content = htmlContent,
                    content_source_url = string.Empty,
                    need_open_comment = 0,
                    only_fans_can_comment = 0
                }
            }
        };
        var url = $"{_options.ApiBaseUrl}/cgi-bin/draft/add?access_token={token}";
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        using var response = await _http.SendAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(text);
        if (doc.RootElement.TryGetProperty("errcode", out var err) && err.GetInt32() != 0)
        {
            var msg = doc.RootElement.TryGetProperty("errmsg", out var m) ? m.GetString() : text;
            throw new InvalidOperationException($"创建草稿失败：{msg}");
        }
        return doc.RootElement.GetProperty("media_id").GetString() ?? string.Empty;
    }

    public async Task<string> SubmitFreePublishAsync(Guid userId, string mediaId, CancellationToken ct)
    {
        var token = await GetAccessTokenAsync(userId, ct);
        var url = $"{_options.ApiBaseUrl}/cgi-bin/freepublish/submit?access_token={token}";
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { media_id = mediaId }), Encoding.UTF8, "application/json")
        };
        using var response = await _http.SendAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(text);
        if (doc.RootElement.TryGetProperty("errcode", out var err) && err.GetInt32() != 0)
        {
            var msg = doc.RootElement.TryGetProperty("errmsg", out var m) ? m.GetString() : text;
            throw new InvalidOperationException($"提交发布失败：{msg}");
        }
        return doc.RootElement.TryGetProperty("publish_id", out var pid)
            ? pid.ToString()
            : mediaId;
    }

    private sealed record WeChatSecrets(string AppId, string AppSecret, string? AuthorName, string? DefaultThumbMediaId);
}

public sealed class WeChatMpPublishPlatform : IShortStoryPublishPlatform
{
    private readonly WeChatMpClient _client;
    private readonly IPublishPlatformStore _store;
    private readonly IFanqieCredentialProtector _protector;

    public WeChatMpPublishPlatform(
        WeChatMpClient client, IPublishPlatformStore store, IFanqieCredentialProtector protector)
    {
        _client = client;
        _store = store;
        _protector = protector;
    }

    public string PlatformKey => PublishPlatformService.PlatformWeChat;

    public async Task<PublishExecutionResult> PublishAsync(PublishContext ctx, CancellationToken ct)
    {
        var cred = await _store.GetCredentialAsync(ctx.UserId, PlatformKey)
            ?? throw new InvalidOperationException("请配置公众号凭证。");
        var secrets = JsonSerializer.Deserialize<WeChatSecretsDto>(_protector.Decrypt(cred.EncryptedSecretsJson));
        var author = secrets?.AuthorName ?? "作者";
        var digest = ctx.PlainText.Length > 120 ? ctx.PlainText[..120] : ctx.PlainText;
        var mediaId = await _client.CreateDraftAsync(ctx.UserId, ctx.Title, author, digest, ctx.HtmlContent, ct);
        return new PublishExecutionResult(mediaId, "已保存公众号草稿");
    }

    private sealed record WeChatSecretsDto(string AppId, string AppSecret, string? AuthorName, string? DefaultThumbMediaId);
}
