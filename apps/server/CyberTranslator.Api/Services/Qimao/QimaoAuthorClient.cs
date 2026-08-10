using System.Net;
using System.Text;
using System.Text.Json;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Api.Services.Fanqie;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Qimao;

public sealed record QimaoAuth(string Cookie, string CsrfToken);

public sealed class QimaoApiException : Exception
{
    public QimaoApiException(string path, int code, string message) : base(message)
    {
        Path = path;
        Code = code;
    }

    public string Path { get; }
    public int Code { get; }
}

public sealed class QimaoAuthorClient
{
    private const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    private readonly HttpClient _httpClient;
    private readonly QimaoOptions _options;

    public QimaoAuthorClient(HttpClient httpClient, IOptions<QimaoOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<JsonElement> GetAsync(
        QimaoAuth auth, string path, Dictionary<string, string>? parameters = null, CancellationToken ct = default)
    {
        var query = BuildQuery(parameters);
        var url = string.IsNullOrEmpty(query) ? $"{_options.BaseUrl}{path}" : $"{_options.BaseUrl}{path}?{query}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        ApplyHeaders(request, auth);
        using var response = await _httpClient.SendAsync(request, ct);
        return await ParseResponseAsync(response, path, ct);
    }

    public async Task<JsonElement> PostAsync(
        QimaoAuth auth,
        string path,
        Dictionary<string, string>? parameters = null,
        string? referer = null,
        CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_options.BaseUrl}{path}");
        if (parameters is { Count: > 0 })
        {
            var body = string.Join('&', parameters.Select(kv =>
                $"{WebUtility.UrlEncode(kv.Key)}={WebUtility.UrlEncode(kv.Value)}"));
            request.Content = new StringContent(body, Encoding.UTF8, "application/x-www-form-urlencoded");
        }
        else
        {
            request.Content = new StringContent(string.Empty, Encoding.UTF8, "application/x-www-form-urlencoded");
        }

        ApplyHeaders(request, auth, referer);
        using var response = await _httpClient.SendAsync(request, ct);
        return await ParseResponseAsync(response, path, ct);
    }

    private void ApplyHeaders(HttpRequestMessage request, QimaoAuth auth, string? referer = null)
    {
        request.Headers.TryAddWithoutValidation("Cookie", auth.Cookie);
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        request.Headers.TryAddWithoutValidation("Accept", "application/json, text/plain, */*");
        request.Headers.TryAddWithoutValidation("Origin", _options.BaseUrl);
        request.Headers.TryAddWithoutValidation("Referer", referer ?? $"{_options.BaseUrl}/");
        if (!string.IsNullOrWhiteSpace(auth.CsrfToken) && !string.IsNullOrWhiteSpace(_options.CsrfHeaderName))
            request.Headers.TryAddWithoutValidation(_options.CsrfHeaderName, auth.CsrfToken);
    }

    private static string BuildQuery(Dictionary<string, string>? parameters)
    {
        if (parameters is null || parameters.Count == 0) return string.Empty;
        return string.Join('&', parameters.Select(kv =>
            $"{WebUtility.UrlEncode(kv.Key)}={WebUtility.UrlEncode(kv.Value)}"));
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
            throw new QimaoApiException(path, (int)response.StatusCode,
                $"返回非 JSON（HTTP {(int)response.StatusCode}）：{text[..Math.Min(text.Length, 120)]}");
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("code", out var codeProp))
                {
                    var code = codeProp.ValueKind == JsonValueKind.Number ? codeProp.GetInt32()
                        : int.TryParse(codeProp.GetString(), out var parsed) ? parsed : -1;
                    if (code != 0)
                    {
                        var message = root.TryGetProperty("message", out var msgProp) ? msgProp.GetString()
                            : root.TryGetProperty("msg", out var altProp) ? altProp.GetString()
                            : "未知错误";
                        var hint = message != null && System.Text.RegularExpressions.Regex.IsMatch(
                            message, "登录|登陆|csrf|权限|未授权|token", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                            ? "（鉴权可能失效，请更新 Cookie / CSRF）"
                            : string.Empty;
                        throw new QimaoApiException(path, code, $"{message}{hint}");
                    }
                }

                if (root.TryGetProperty("errno", out var errnoProp) && errnoProp.GetInt32() != 0)
                {
                    var message = root.TryGetProperty("errmsg", out var errMsg) ? errMsg.GetString() : "未知错误";
                    throw new QimaoApiException(path, errnoProp.GetInt32(), message ?? "未知错误");
                }
            }

            return root.TryGetProperty("data", out var dataProp)
                ? dataProp.Clone()
                : root.Clone();
        }
    }
}

public sealed record QimaoDraftInfo(string ItemId, string VolumeId, string VolumeName);

public sealed class QimaoAuthorService
{
    private readonly QimaoAuthorClient _client;
    private readonly QimaoOptions _options;

    public QimaoAuthorService(QimaoAuthorClient client, IOptions<QimaoOptions> options)
    {
        _client = client;
        _options = options.Value;
    }

    public async Task VerifyCredentialAsync(QimaoAuth auth, CancellationToken ct = default)
        => await _client.GetAsync(auth, _options.AccountInfoPath, ct: ct);

    public async Task<IReadOnlyList<QimaoBookSummaryDto>> ListBooksAsync(QimaoAuth auth, CancellationToken ct = default)
    {
        var data = await _client.GetAsync(auth, _options.BookListPath, new()
        {
            ["page_index"] = "0",
            ["page_count"] = "50",
            ["page"] = "1",
            ["page_size"] = "50"
        }, ct);

        var list = ExtractArray(data, "book_list", "list", "books", "data");
        return list.Select(ParseBookSummary).Where(b => b != null).Cast<QimaoBookSummaryDto>().ToList();
    }

    public async Task<QimaoBookSummaryDto?> GetBookAsync(QimaoAuth auth, string bookId, CancellationToken ct = default)
        => (await ListBooksAsync(auth, ct)).FirstOrDefault(b => b.BookId == bookId);

    public async Task<IReadOnlyList<QimaoCategoryDto>> ListCategoriesAsync(QimaoAuth auth, CancellationToken ct = default)
    {
        var data = await _client.GetAsync(auth, _options.CategoryListPath, ct: ct);
        var list = ExtractArray(data, "category_list", "list", "categories");
        return list.Select(item => new QimaoCategoryDto(
            item.TryGetProperty("category_id", out var id) ? id.GetInt32()
                : item.TryGetProperty("id", out var altId) ? altId.GetInt32() : 0,
            item.TryGetProperty("category_name", out var name) ? name.GetString() ?? string.Empty
                : item.TryGetProperty("name", out var altName) ? altName.GetString() ?? string.Empty : string.Empty
        )).Where(c => c.CategoryId > 0).ToList();
    }

    public async Task<string> CreateBookAsync(
        QimaoAuth auth, string title, int categoryId, int gender = 0, CancellationToken ct = default)
    {
        var data = await _client.PostAsync(auth, _options.CreateBookPath, new()
        {
            ["book_name"] = title,
            ["title"] = title,
            ["category_id"] = categoryId.ToString(),
            ["gender"] = gender.ToString(),
            ["creation_status"] = "0"
        }, ct: ct);

        return ExtractId(data, "book_id", "id", "item_id")
            ?? throw new InvalidOperationException("创建七猫新书失败：响应中未找到 book_id。");
    }

    public async Task<IReadOnlyList<QimaoVolumeDto>> ListVolumesAsync(
        QimaoAuth auth, string bookId, CancellationToken ct = default)
    {
        var data = await _client.GetAsync(auth, _options.VolumeListPath, new() { ["book_id"] = bookId }, ct);
        var list = ExtractArray(data, "volume_list", "list", "volumes");
        return list.Select(v => new QimaoVolumeDto(
            v.TryGetProperty("volume_id", out var id) ? id.ToString() : string.Empty,
            v.TryGetProperty("volume_name", out var name) ? name.GetString() : null
        )).Where(v => !string.IsNullOrWhiteSpace(v.VolumeId)).ToList();
    }

    public async Task<IReadOnlyList<QimaoChapterRemoteDto>> ListChaptersAsync(
        QimaoAuth auth, string bookId, string volumeId, CancellationToken ct = default)
    {
        var data = await _client.GetAsync(auth, _options.ChapterListPath, new()
        {
            ["book_id"] = bookId,
            ["volume_id"] = volumeId,
            ["page_index"] = "0",
            ["page_count"] = "100"
        }, ct);

        var list = ExtractArray(data, "chapter_list", "list", "chapters");
        return list.Select(ch => new QimaoChapterRemoteDto(
            ch.TryGetProperty("item_id", out var itemId) ? itemId.ToString()
                : ch.TryGetProperty("chapter_id", out var chId) ? chId.ToString() : string.Empty,
            ch.TryGetProperty("title", out var title) ? title.GetString()
                : ch.TryGetProperty("chapter_name", out var chName) ? chName.GetString() : null,
            ch.TryGetProperty("status", out var status) ? status.GetInt32() : null,
            ch.TryGetProperty("publish_time", out var publishTime) ? publishTime.GetInt64() : null
        )).Where(ch => !string.IsNullOrWhiteSpace(ch.ItemId)).ToList();
    }

    public async Task<QimaoDraftInfo> NewDraftAsync(
        QimaoAuth auth, string bookId, bool reuseExisting = false, CancellationToken ct = default)
    {
        var data = await _client.PostAsync(auth, _options.NewDraftPath, new()
        {
            ["book_id"] = bookId,
            ["need_reuse"] = reuseExisting ? "1" : "0"
        }, ct: ct);

        var itemId = ExtractId(data, "item_id", "chapter_id", "id") ?? string.Empty;
        var (volumeId, volumeName) = ParseDefaultVolume(data);
        return new QimaoDraftInfo(itemId, volumeId, volumeName);
    }

    public async Task SaveDraftContentAsync(
        QimaoAuth auth, string bookId, QimaoDraftInfo draft, string title, string contentHtml, CancellationToken ct = default)
    {
        await _client.PostAsync(auth, _options.SaveDraftPath, new()
        {
            ["item_id"] = draft.ItemId,
            ["chapter_id"] = draft.ItemId,
            ["book_id"] = bookId,
            ["title"] = title,
            ["chapter_name"] = title,
            ["content"] = contentHtml,
            ["chapter_content"] = contentHtml,
            ["volume_id"] = draft.VolumeId,
            ["volume_name"] = draft.VolumeName
        }, ct: ct);
    }

    public async Task<IReadOnlyList<QimaoShortStorySummaryDto>> ListShortStoriesAsync(
        QimaoAuth auth, CancellationToken ct = default)
    {
        var data = await _client.GetAsync(auth, _options.ShortStoryListPath, new()
        {
            ["page_index"] = "0",
            ["page_count"] = "50"
        }, ct);

        var list = ExtractArray(data, "story_list", "list", "short_story_list");
        return list.Select(ParseShortStorySummary).Where(s => s is not null).Cast<QimaoShortStorySummaryDto>().ToList();
    }

    public async Task<string> CreateShortStoryAsync(
        QimaoAuth auth, string title, string? synopsis, int gender, int? categoryId, CancellationToken ct = default)
    {
        var parameters = new Dictionary<string, string>();
        if (!string.IsNullOrWhiteSpace(title)) parameters["title"] = title;
        if (!string.IsNullOrWhiteSpace(synopsis)) parameters["intro"] = synopsis;
        parameters["gender"] = gender.ToString();
        if (categoryId is > 0) parameters["category_id"] = categoryId.Value.ToString();

        var data = await _client.PostAsync(auth, _options.ShortStoryCreatePath, parameters, ct: ct);
        return ExtractId(data, "item_id", "story_id", "book_id", "id")
            ?? throw new InvalidOperationException("创建七猫短篇失败：响应中未找到 item_id。");
    }

    public async Task<string> SaveShortStoryContentAsync(
        QimaoAuth auth, string storyId, string title, string htmlContent, CancellationToken ct = default)
    {
        if (UseArticleApiForShortStory())
            return await SaveShortStoryContentViaArticleAsync(auth, storyId, title, htmlContent, true, ct);

        var referer = _options.ShortStoryEditorUrlPattern.Replace("{storyId}", storyId);
        var data = await _client.PostAsync(auth, _options.ShortStorySavePath, new()
        {
            ["item_id"] = storyId,
            ["story_id"] = storyId,
            ["book_id"] = storyId,
            ["title"] = title,
            ["content"] = htmlContent,
            ["chapter_content"] = htmlContent
        }, $"{_options.BaseUrl}{referer}", ct);

        return ExtractId(data, "item_id", "story_id") ?? storyId;
    }

    public async Task<string> SaveShortStoryContentViaArticleAsync(
        QimaoAuth auth, string storyId, string title, string htmlContent, bool reuseExisting, CancellationToken ct)
    {
        var draft = await NewDraftAsync(auth, storyId, reuseExisting, ct);
        await SaveDraftContentAsync(auth, storyId, draft, title, htmlContent, ct);
        return draft.ItemId;
    }

    private bool UseArticleApiForShortStory()
        => string.Equals(_options.ShortStoryPublishMode, "article", StringComparison.OrdinalIgnoreCase);

    private static List<JsonElement> ExtractArray(JsonElement data, params string[] keys)
    {
        if (data.ValueKind == JsonValueKind.Array)
            return data.EnumerateArray().ToList();

        foreach (var key in keys)
        {
            if (data.TryGetProperty(key, out var prop) && prop.ValueKind == JsonValueKind.Array)
                return prop.EnumerateArray().ToList();
        }

        return [];
    }

    private static string? ExtractId(JsonElement data, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (data.TryGetProperty(key, out var prop) && !string.IsNullOrWhiteSpace(prop.ToString()))
                return prop.ToString();
        }

        if (data.ValueKind is JsonValueKind.String or JsonValueKind.Number)
            return data.ToString();

        return null;
    }

    private static QimaoBookSummaryDto? ParseBookSummary(JsonElement item)
    {
        var bookId = item.TryGetProperty("book_id", out var id) ? id.ToString()
            : item.TryGetProperty("id", out var altId) ? altId.ToString() : null;
        if (string.IsNullOrWhiteSpace(bookId)) return null;

        return new QimaoBookSummaryDto(
            bookId,
            item.TryGetProperty("book_name", out var name) ? name.GetString() ?? bookId
                : item.TryGetProperty("title", out var title) ? title.GetString() ?? bookId : bookId,
            item.TryGetProperty("word_count", out var wc) && wc.TryGetInt64(out var w) ? w : null,
            item.TryGetProperty("read_count", out var rc) && rc.TryGetInt64(out var r) ? r : null,
            item.TryGetProperty("creation_status", out var cs) ? cs.GetInt32()
                : item.TryGetProperty("status", out var st) ? st.GetInt32() : null);
    }

    private static QimaoShortStorySummaryDto? ParseShortStorySummary(JsonElement item)
    {
        var id = item.TryGetProperty("story_id", out var sid) ? sid.ToString()
            : item.TryGetProperty("book_id", out var bid) ? bid.ToString()
            : item.TryGetProperty("item_id", out var iid) ? iid.ToString()
            : item.TryGetProperty("id", out var idProp) ? idProp.ToString()
            : string.Empty;
        if (string.IsNullOrWhiteSpace(id)) return null;

        var name = item.TryGetProperty("title", out var title) ? title.GetString()
            : item.TryGetProperty("book_name", out var bookName) ? bookName.GetString()
            : item.TryGetProperty("name", out var nameProp) ? nameProp.GetString()
            : string.Empty;

        long? wordCount = item.TryGetProperty("word_count", out var wc) && wc.TryGetInt64(out var w) ? w : null;
        return new QimaoShortStorySummaryDto(id, name ?? string.Empty, wordCount);
    }

    private static (string VolumeId, string VolumeName) ParseDefaultVolume(JsonElement data)
    {
        var volumeId = data.TryGetProperty("volume_id", out var idProp) ? idProp.ToString() : string.Empty;
        var volumeName = "正文";
        if (data.TryGetProperty("volume_name", out var vn) && !string.IsNullOrWhiteSpace(vn.GetString()))
            volumeName = vn.GetString()!;
        return (volumeId, volumeName);
    }
}

public sealed record QimaoBookSummaryDto(string BookId, string BookName, long? WordCount, long? ReadCount, int? CreationStatus);
public sealed record QimaoCategoryDto(int CategoryId, string Name);
public sealed record QimaoVolumeDto(string VolumeId, string? VolumeName);
public sealed record QimaoChapterRemoteDto(string ItemId, string? Title, int? Status, long? PublishTime);
public sealed record QimaoShortStorySummaryDto(string StoryId, string Title, long? WordCount);
