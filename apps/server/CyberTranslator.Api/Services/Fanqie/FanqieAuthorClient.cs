using System.Net;
using System.Text;
using System.Text.Json;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Fanqie;

public sealed record FanqieAuth(string Cookie, string CsrfToken);

public sealed class FanqieApiException : Exception
{
    public FanqieApiException(string path, int code, string message) : base(message)
    {
        Path = path;
        Code = code;
    }

    public string Path { get; }
    public int Code { get; }
}

public sealed class FanqieAuthorClient
{
    public const string BaseUrl = "https://fanqienovel.com";
    private const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/148.0.0.0 Safari/537.36";

    private static readonly Dictionary<string, string> CommonParams = new()
    {
        ["aid"] = "2503",
        ["app_name"] = "muye_novel"
    };

    private readonly HttpClient _httpClient;

    public FanqieAuthorClient(HttpClient httpClient) => _httpClient = httpClient;

    public async Task<JsonElement> GetAsync(FanqieAuth auth, string path, Dictionary<string, string>? parameters = null, CancellationToken ct = default)
    {
        var query = BuildQuery(parameters);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}{path}?{query}");
        ApplyHeaders(request, auth);
        using var response = await _httpClient.SendAsync(request, ct);
        return await ParseResponseAsync(response, path, ct);
    }

    public async Task<JsonElement> PostAsync(
        FanqieAuth auth,
        string path,
        Dictionary<string, string>? parameters = null,
        CancellationToken ct = default)
        => await PostAsync(auth, path, parameters, null, ct);

    public async Task<JsonElement> PostAsync(
        FanqieAuth auth,
        string path,
        Dictionary<string, string>? parameters,
        string? referer,
        CancellationToken ct)
    {
        var body = BuildFormBody(parameters);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}{path}")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/x-www-form-urlencoded")
        };
        ApplyHeaders(request, auth, referer);
        using var response = await _httpClient.SendAsync(request, ct);
        return await ParseResponseAsync(response, path, ct);
    }

    private static void ApplyHeaders(HttpRequestMessage request, FanqieAuth auth, string? referer = null)
    {
        request.Headers.TryAddWithoutValidation("Cookie", auth.Cookie);
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        request.Headers.TryAddWithoutValidation("Accept", "application/json, text/plain, */*");
        request.Headers.TryAddWithoutValidation("Origin", BaseUrl);
        request.Headers.TryAddWithoutValidation("Referer", referer ?? $"{BaseUrl}/main/writer/");
        request.Headers.TryAddWithoutValidation("X-Secsdk-Csrf-Token", auth.CsrfToken);
    }

    private static void ApplyHeaders(HttpRequestMessage request, FanqieAuth auth)
        => ApplyHeaders(request, auth, null);

    private static string BuildQuery(Dictionary<string, string>? parameters)
    {
        var pairs = new List<string>(CommonParams.Count + (parameters?.Count ?? 0));
        foreach (var kv in CommonParams) pairs.Add($"{WebUtility.UrlEncode(kv.Key)}={WebUtility.UrlEncode(kv.Value)}");
        if (parameters != null)
        {
            foreach (var kv in parameters) pairs.Add($"{WebUtility.UrlEncode(kv.Key)}={WebUtility.UrlEncode(kv.Value)}");
        }
        return string.Join('&', pairs);
    }

    private static string BuildFormBody(Dictionary<string, string>? parameters)
    {
        var dict = new Dictionary<string, string>(CommonParams);
        if (parameters != null)
        {
            foreach (var kv in parameters) dict[kv.Key] = kv.Value;
        }
        return string.Join('&', dict.Select(kv => $"{WebUtility.UrlEncode(kv.Key)}={WebUtility.UrlEncode(kv.Value)}"));
    }

    private static async Task<JsonElement> ParseResponseAsync(HttpResponseMessage response, string path, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(text);
        }
        catch (JsonException)
        {
            throw new FanqieApiException(path, (int)response.StatusCode, $"返回非 JSON（HTTP {(int)response.StatusCode}）：{text[..Math.Min(text.Length, 120)]}");
        }

        using (doc)
        {
            var root = doc.RootElement;
            var code = root.TryGetProperty("code", out var codeProp) ? codeProp.GetInt32() : -1;
            if (code != 0)
            {
                var message = root.TryGetProperty("message", out var msgProp) ? msgProp.GetString()
                    : root.TryGetProperty("msg", out var altProp) ? altProp.GetString()
                    : "未知错误";
                var hint = code == -2 ? "（参数有误）"
                    : message != null && System.Text.RegularExpressions.Regex.IsMatch(message, "登录|登陆|csrf|权限|未授权|token", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                        ? "（鉴权可能失效，请更新 Cookie / CSRF）"
                        : string.Empty;
                throw new FanqieApiException(path, code, $"{message}{hint}");
            }

            return root.TryGetProperty("data", out var dataProp)
                ? dataProp.Clone()
                : JsonDocument.Parse("{}").RootElement.Clone();
        }
    }
}

public sealed record FanqieDraftInfo(string ItemId, string VolumeId, string VolumeName);

public sealed record FanqiePublishResult(string ItemId, bool Timed, long? TimerTime);

public sealed class FanqieAuthorService
{
    private readonly FanqieAuthorClient _client;
    private readonly FanqieOptions _options;

    public FanqieAuthorService(FanqieAuthorClient client, IOptions<FanqieOptions> options)
    {
        _client = client;
        _options = options.Value;
    }

    public async Task<IReadOnlyList<FanqieBookSummaryDto>> ListBooksAsync(FanqieAuth auth, CancellationToken ct = default)
    {
        var data = await _client.GetAsync(auth, "/api/author/book/book_list/v0", new()
        {
            ["page_index"] = "0",
            ["page_count"] = "50"
        }, ct);

        var list = data.ValueKind switch
        {
            JsonValueKind.Array => data.EnumerateArray().ToList(),
            _ when data.TryGetProperty("book_list", out var bookList) => bookList.EnumerateArray().ToList(),
            _ when data.TryGetProperty("list", out var altList) => altList.EnumerateArray().ToList(),
            _ => new List<JsonElement>()
        };

        return list.Select(ParseBookSummary).Where(b => b != null).Cast<FanqieBookSummaryDto>().ToList();
    }

    public async Task<FanqieBookSummaryDto?> GetBookAsync(FanqieAuth auth, string bookId, CancellationToken ct = default)
        => (await ListBooksAsync(auth, ct)).FirstOrDefault(b => b.BookId == bookId);

    public async Task<IReadOnlyList<FanqieCategoryDto>> ListCategoriesAsync(FanqieAuth auth, CancellationToken ct = default)
    {
        var data = await _client.GetAsync(auth, "/api/author/book/category_list/v0", ct: ct);
        var list = data.ValueKind == JsonValueKind.Array
            ? data.EnumerateArray().ToList()
            : data.TryGetProperty("category_list", out var cats) ? cats.EnumerateArray().ToList() : new List<JsonElement>();

        return list.Select(item => new FanqieCategoryDto(
            item.TryGetProperty("category_id", out var id) ? id.GetInt32() : item.TryGetProperty("id", out var altId) ? altId.GetInt32() : 0,
            item.TryGetProperty("category_name", out var name) ? name.GetString() ?? string.Empty
                : item.TryGetProperty("name", out var altName) ? altName.GetString() ?? string.Empty : string.Empty
        )).Where(c => c.CategoryId > 0).ToList();
    }

    public async Task<string> CreateBookAsync(FanqieAuth auth, string title, int categoryId, int gender = 0, CancellationToken ct = default)
    {
        var data = await _client.PostAsync(auth, "/api/author/book/create/v0/", new()
        {
            ["book_name"] = title,
            ["category_id"] = categoryId.ToString(),
            ["gender"] = gender.ToString(),
            ["creation_status"] = "0",
            ["book_status"] = "0"
        }, ct);

        if (data.TryGetProperty("book_id", out var bookId)) return bookId.ToString();
        if (data.ValueKind == JsonValueKind.String || data.ValueKind == JsonValueKind.Number) return data.ToString();
        throw new InvalidOperationException("创建番茄新书失败：响应中未找到 book_id。");
    }

    public async Task<IReadOnlyList<FanqieVolumeDto>> ListVolumesAsync(FanqieAuth auth, string bookId, CancellationToken ct = default)
    {
        var data = await _client.GetAsync(auth, "/api/author/volume/volume_list/v1", new() { ["book_id"] = bookId }, ct);
        var list = data.ValueKind == JsonValueKind.Array
            ? data.EnumerateArray().ToList()
            : data.TryGetProperty("volume_list", out var volumes) ? volumes.EnumerateArray().ToList() : new List<JsonElement>();

        return list.Select(v => new FanqieVolumeDto(
            v.TryGetProperty("volume_id", out var id) ? id.ToString() : string.Empty,
            v.TryGetProperty("volume_name", out var name) ? name.GetString() : null
        )).Where(v => !string.IsNullOrWhiteSpace(v.VolumeId)).ToList();
    }

    public async Task<IReadOnlyList<FanqieChapterRemoteDto>> ListChaptersAsync(
        FanqieAuth auth, string bookId, string volumeId, CancellationToken ct = default)
    {
        var data = await _client.GetAsync(auth, "/api/author/chapter/chapter_list/v1", new()
        {
            ["book_id"] = bookId,
            ["volume_id"] = volumeId,
            ["page_index"] = "0",
            ["page_count"] = "100",
            ["status"] = "0",
            ["must_have_correction_feedback"] = "0",
            ["need_correction_feedback_num"] = "1",
            ["sort"] = string.Empty
        }, ct);

        var list = data.ValueKind == JsonValueKind.Array
            ? data.EnumerateArray().ToList()
            : data.TryGetProperty("chapter_list", out var chapters) ? chapters.EnumerateArray().ToList() : new List<JsonElement>();

        return list.Select(ch => new FanqieChapterRemoteDto(
            ch.TryGetProperty("item_id", out var itemId) ? itemId.ToString() : string.Empty,
            ch.TryGetProperty("title", out var title) ? title.GetString() : null,
            ch.TryGetProperty("status", out var status) ? status.GetInt32() : null,
            ch.TryGetProperty("publish_time", out var publishTime) ? publishTime.GetInt64() : null
        )).Where(ch => !string.IsNullOrWhiteSpace(ch.ItemId)).ToList();
    }

    public async Task<FanqieDraftInfo> NewDraftAsync(FanqieAuth auth, string bookId, CancellationToken ct = default)
        => await NewDraftAsync(auth, bookId, reuseExisting: false, ct);

    public async Task<FanqieDraftInfo> NewDraftAsync(
        FanqieAuth auth, string bookId, bool reuseExisting, CancellationToken ct = default)
    {
        var data = await _client.PostAsync(auth, "/api/author/article/new_article/v0/", new()
        {
            ["book_id"] = bookId,
            ["need_reuse"] = reuseExisting ? "1" : "0"
        }, ct);

        var itemId = data.TryGetProperty("item_id", out var itemProp) ? itemProp.ToString() : string.Empty;
        var (volumeId, volumeName) = ParseDefaultVolume(data);
        return new FanqieDraftInfo(itemId, volumeId, volumeName);
    }

    public async Task SaveDraftContentAsync(
        FanqieAuth auth, string bookId, FanqieDraftInfo draft, string title, string contentHtml, CancellationToken ct = default)
    {
        await _client.PostAsync(auth, "/api/author/article/cover_article/v0/", new()
        {
            ["item_id"] = draft.ItemId,
            ["book_id"] = bookId,
            ["title"] = title,
            ["content"] = contentHtml,
            ["volume_id"] = draft.VolumeId,
            ["volume_name"] = draft.VolumeName
        }, ct);
    }

    public async Task<FanqiePublishResult> PublishExistingDraftAsync(
        FanqieAuth auth,
        string bookId,
        FanqieDraftInfo draft,
        string title,
        string contentHtml,
        long? timerTimeUnixSeconds = null,
        CancellationToken ct = default)
    {
        var timed = timerTimeUnixSeconds is > 0;
        await _client.PostAsync(auth, "/api/author/publish_article/v0/", new()
        {
            ["item_id"] = draft.ItemId,
            ["book_id"] = bookId,
            ["content"] = contentHtml,
            ["title"] = title,
            ["volume_id"] = draft.VolumeId,
            ["volume_name"] = draft.VolumeName,
            ["timer_status"] = timed ? "1" : "0",
            ["timer_time"] = timed ? timerTimeUnixSeconds!.Value.ToString() : "0",
            ["publish_status"] = "1",
            ["need_pay"] = "0",
            ["use_ai"] = "2",
            ["device_platform"] = "pc",
            ["speak_type"] = "0",
            ["timer_chapter_preview"] = "[]",
            ["has_chapter_ad"] = "false",
            ["chapter_ad_types"] = string.Empty
        }, ct);

        return new FanqiePublishResult(draft.ItemId, timed, timed ? timerTimeUnixSeconds : null);
    }

    public async Task<FanqiePublishResult> PublishChapterAsync(
        FanqieAuth auth,
        string bookId,
        string title,
        string contentHtml,
        long? timerTimeUnixSeconds = null,
        CancellationToken ct = default)
    {
        var draft = await NewDraftAsync(auth, bookId, ct);
        await SaveDraftContentAsync(auth, bookId, draft, title, contentHtml, ct);
        return await PublishExistingDraftAsync(auth, bookId, draft, title, contentHtml, timerTimeUnixSeconds, ct);
    }

    public async Task VerifyCredentialAsync(FanqieAuth auth, CancellationToken ct = default)
    {
        await _client.GetAsync(auth, "/api/author/account/info/v0", ct: ct);
    }

    private static FanqieBookSummaryDto? ParseBookSummary(JsonElement item)
    {
        var bookId = item.TryGetProperty("book_id", out var id) ? id.ToString() : null;
        if (string.IsNullOrWhiteSpace(bookId)) return null;
        return new FanqieBookSummaryDto(
            bookId,
            item.TryGetProperty("book_name", out var name) ? name.GetString() ?? bookId : bookId,
            item.TryGetProperty("word_count", out var wc) ? wc.GetInt64() : null,
            item.TryGetProperty("read_count", out var rc) ? rc.GetInt64() : null,
            item.TryGetProperty("creation_status", out var cs) ? cs.GetInt32()
                : item.TryGetProperty("status", out var st) ? st.GetInt32() : null);
    }

    private static (string VolumeId, string VolumeName) ParseDefaultVolume(JsonElement data)
    {
        var volumeId = data.TryGetProperty("volume_id", out var idProp) ? idProp.ToString() : string.Empty;
        var volumeName = "正文";
        try
        {
            if (data.TryGetProperty("volume_data", out var volumeDataProp))
            {
                JsonElement volumeArray;
                if (volumeDataProp.ValueKind == JsonValueKind.String)
                {
                    using var parsed = JsonDocument.Parse(volumeDataProp.GetString() ?? "[]");
                    volumeArray = parsed.RootElement;
                }
                else volumeArray = volumeDataProp;

                if (volumeArray.ValueKind == JsonValueKind.Array)
                {
                    JsonElement? hit = null;
                    foreach (var volume in volumeArray.EnumerateArray())
                    {
                        if (volume.TryGetProperty("volume_id", out var vid) && vid.ToString() == volumeId)
                        {
                            hit = volume;
                            break;
                        }
                        hit ??= volume;
                    }
                    if (hit?.TryGetProperty("volume_name", out var vn) == true && !string.IsNullOrWhiteSpace(vn.GetString()))
                        volumeName = vn.GetString()!;
                }
            }
        }
        catch
        {
            /* use default */
        }

        return (volumeId, volumeName);
    }

    public async Task<IReadOnlyList<FanqieShortStorySummaryDto>> ListShortStoriesAsync(FanqieAuth auth, CancellationToken ct = default)
    {
        var data = await _client.GetAsync(auth, _options.ShortStoryListPath, new()
        {
            ["page_index"] = "0",
            ["page_count"] = "50"
        }, ct);

        var list = data.ValueKind switch
        {
            JsonValueKind.Array => data.EnumerateArray().ToList(),
            _ when data.TryGetProperty("story_list", out var stories) => stories.EnumerateArray().ToList(),
            _ when data.TryGetProperty("list", out var alt) => alt.EnumerateArray().ToList(),
            _ => new List<JsonElement>()
        };

        return list.Select(ParseShortStorySummary).Where(s => s is not null).Cast<FanqieShortStorySummaryDto>().ToList();
    }

    public async Task<string> CreateShortStoryAsync(
        FanqieAuth auth, string title, string? synopsis, int gender, int? categoryId, CancellationToken ct = default)
    {
        // 抓包确认：POST /api/author/short_article/new/v0/ 返回 data.item_id，即 publish-short 编辑页作品 ID
        var referer = $"{FanqieAuthorClient.BaseUrl}/main/writer/short-manage";
        var data = await _client.PostAsync(auth, _options.ShortStoryCreatePath, null, referer, ct);
        if (data.TryGetProperty("item_id", out var itemId) && !string.IsNullOrWhiteSpace(itemId.ToString()))
            return itemId.ToString();
        if (data.TryGetProperty("story_id", out var storyId)) return storyId.ToString();
        if (data.TryGetProperty("book_id", out var bookId)) return bookId.ToString();
        throw new InvalidOperationException("创建番茄短故事失败：响应中未找到 item_id。");
    }

    public async Task<string> SaveShortStoryContentAsync(
        FanqieAuth auth, string storyId, string title, string htmlContent, CancellationToken ct = default)
    {
        if (UseArticleApiForShortStory())
        {
            return await SaveShortStoryContentViaArticleAsync(auth, storyId, title, htmlContent, reuseExistingDraft: true, ct);
        }

        return await SaveShortStoryDraftViaCoverApiAsync(auth, storyId, title, htmlContent, itemVersion: -1, ct: ct);
    }

    /// <summary>
    /// 抓包确认：publish-short 编辑页存草稿走 POST /api/author/short_article/cover/v0/
    /// </summary>
    public async Task<string> SaveShortStoryDraftViaCoverApiAsync(
        FanqieAuth auth,
        string storyId,
        string title,
        string htmlContent,
        int itemVersion = -1,
        string? thumbUri = null,
        string? bookThumbUri = null,
        CancellationToken ct = default)
    {
        var multiTitle = JsonSerializer.Serialize(new[] { title });
        var referer = $"{FanqieAuthorClient.BaseUrl}/main/writer/publish-short/{storyId}";
        var data = await _client.PostAsync(auth, _options.ShortStorySavePath, new()
        {
            ["item_id"] = storyId,
            ["content"] = htmlContent,
            ["thumb_uri"] = thumbUri ?? string.Empty,
            ["book_thumb_uri"] = bookThumbUri ?? string.Empty,
            ["item_version"] = itemVersion.ToString(),
            ["multi_title"] = multiTitle,
            ["sign_type"] = "1",
            ["activity_flag"] = "0"
        }, referer, ct);

        if (data.TryGetProperty("item_id", out var itemId) && !string.IsNullOrWhiteSpace(itemId.ToString()))
            return itemId.ToString();
        return storyId;
    }

    public async Task<string> SaveShortStoryContentViaArticleAsync(
        FanqieAuth auth,
        string storyId,
        string title,
        string htmlContent,
        bool reuseExistingDraft = true,
        CancellationToken ct = default)
    {
        var draft = await NewDraftAsync(auth, storyId, reuseExistingDraft, ct);
        await SaveDraftContentAsync(auth, storyId, draft, title, htmlContent, ct);
        return draft.ItemId;
    }

    public async Task<FanqiePublishResult> PublishShortStoryAsync(
        FanqieAuth auth, string storyId, string itemId, string title, string htmlContent, CancellationToken ct = default)
    {
        if (UseArticleApiForShortStory())
        {
            return await PublishShortStoryViaArticleAsync(auth, storyId, title, htmlContent, publish: true, ct);
        }

        await SaveShortStoryContentAsync(auth, storyId, title, htmlContent, ct);
        var data = await _client.PostAsync(auth, _options.ShortStoryPublishPath, new()
        {
            ["story_id"] = storyId,
            ["book_id"] = storyId,
            ["item_id"] = itemId,
            ["title"] = title,
            ["content"] = htmlContent,
            ["publish_status"] = "1",
            ["use_ai"] = "2",
            ["device_platform"] = "pc"
        }, ct);

        var publishedItemId = data.TryGetProperty("item_id", out var iid) ? iid.ToString() : itemId;
        return new FanqiePublishResult(publishedItemId, false, null);
    }

    public async Task<FanqiePublishResult> PublishShortStoryViaArticleAsync(
        FanqieAuth auth,
        string storyId,
        string title,
        string htmlContent,
        bool publish,
        CancellationToken ct = default)
    {
        var draft = await NewDraftAsync(auth, storyId, reuseExisting: true, ct);
        await SaveDraftContentAsync(auth, storyId, draft, title, htmlContent, ct);
        if (!publish)
        {
            return new FanqiePublishResult(draft.ItemId, false, null);
        }

        return await PublishExistingDraftAsync(auth, storyId, draft, title, htmlContent, null, ct);
    }

    private bool UseArticleApiForShortStory()
        => !string.Equals(_options.ShortStoryPublishMode, "dedicated", StringComparison.OrdinalIgnoreCase);

    private static FanqieShortStorySummaryDto? ParseShortStorySummary(JsonElement item)
    {
        var id = item.TryGetProperty("story_id", out var sid) ? sid.ToString()
            : item.TryGetProperty("book_id", out var bid) ? bid.ToString()
            : item.TryGetProperty("id", out var idProp) ? idProp.ToString()
            : string.Empty;
        if (string.IsNullOrWhiteSpace(id)) return null;

        var name = item.TryGetProperty("title", out var title) ? title.GetString()
            : item.TryGetProperty("book_name", out var bookName) ? bookName.GetString()
            : item.TryGetProperty("name", out var nameProp) ? nameProp.GetString()
            : string.Empty;

        long? wordCount = item.TryGetProperty("word_count", out var wc) && wc.TryGetInt64(out var w) ? w : null;
        return new FanqieShortStorySummaryDto(id, name ?? string.Empty, wordCount);
    }
}

public sealed record FanqieBookSummaryDto(string BookId, string BookName, long? WordCount, long? ReadCount, int? CreationStatus);
public sealed record FanqieCategoryDto(int CategoryId, string Name);
public sealed record FanqieVolumeDto(string VolumeId, string? VolumeName);
public sealed record FanqieChapterRemoteDto(string ItemId, string? Title, int? Status, long? PublishTime);
public sealed record FanqieShortStorySummaryDto(string StoryId, string Title, long? WordCount);
