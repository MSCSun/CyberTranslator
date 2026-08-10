using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Music.Providers;

/// <summary>
/// Suno-API 代理（文档见 tools/snno-api-doc）。
/// 歌词由 DeepSeek 等 LLM 生成后，通过 /api/music/create/custom 提交。
/// </summary>
public sealed class SunoMusicProvider : IMusicProvider
{
    public const string DownloadHttpClientName = "SunoMusicProvider.Download";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MusicOptions _options;
    private readonly ILogger<SunoMusicProvider> _logger;

    public SunoMusicProvider(
        IHttpClientFactory httpClientFactory,
        IOptions<MusicOptions> options,
        ILogger<SunoMusicProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public string ProviderName => "Suno";

    public async Task<MusicGenerationHandle> SubmitAsync(
        MusicGenerationRequest request,
        string? apiKey,
        CancellationToken ct)
    {
        var key = ResolveApiKey(apiKey);
        var baseUrl = ResolveBaseUrl(request.ApiBaseUrl);
        var model = ResolveModel(request.ModelName);
        var client = _httpClientFactory.CreateClient(nameof(SunoMusicProvider));

        var hasLyrics = !string.IsNullOrWhiteSpace(request.Lyrics);
        var useInstrumental = request.Instrumental || !hasLyrics;

        HttpResponseMessage response;
        if (hasLyrics && !request.Instrumental)
        {
            var styleTags = BuildStyleTags(request);
            var payload = new Dictionary<string, object?>
            {
                ["lyrics"] = MusicSunoCompliance.PrepareLyrics(request.Lyrics!),
                ["style_tags"] = styleTags,
                ["song_title"] = string.IsNullOrWhiteSpace(request.SongTitle) ? null : request.SongTitle.Trim(),
                ["model"] = model,
                ["instrumental"] = false,
                ["wait_completion"] = false
            };
            if (!string.IsNullOrWhiteSpace(request.NegativeTags))
            {
                payload["negative_tags"] = request.NegativeTags.Trim();
            }

            response = await PostJsonAsync(client, baseUrl, "/api/music/create/custom", payload, key, ct);
        }
        else
        {
            var description = !string.IsNullOrWhiteSpace(request.DescriptionOverride)
                ? request.DescriptionOverride.Trim()
                : BuildDescription(request);
            response = await PostJsonAsync(client, baseUrl, "/api/music/create", new
            {
                description,
                model,
                instrumental = useInstrumental,
                wait_completion = false
            }, key, ct);
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Suno 提交失败：{response.StatusCode} {MusicSunoCompliance.TranslateError(ParseErrorMessage(body))}");
        }

        var songs = ParseSongArray(body);
        if (songs.Count == 0)
        {
            throw new InvalidOperationException("Suno 未返回歌曲任务。");
        }

        if (songs.Count > 1)
        {
            _logger.LogInformation("Suno returned {Count} songs, using first: {SongId}", songs.Count, songs[0].SongId);
        }

        var first = songs[0];
        if (first.Status == "failed" && !string.IsNullOrWhiteSpace(first.ErrorMessage))
        {
            throw new InvalidOperationException(MusicSunoCompliance.TranslateError(first.ErrorMessage));
        }

        var externalJobId = SerializeJobRef(first.SongId, model, baseUrl);
        return new MusicGenerationHandle(externalJobId, ProviderName);
    }

    public async Task<MusicGenerationStatus> PollAsync(string externalJobId, string? apiKey, CancellationToken ct)
    {
        var jobRef = SunoJobRef.Parse(externalJobId);
        var key = ResolveApiKey(apiKey);
        var client = _httpClientFactory.CreateClient(nameof(SunoMusicProvider));

        var response = await PostJsonAsync(client, jobRef.BaseUrl, "/api/music/query", new
        {
            song_ids = jobRef.SongId,
            model = jobRef.Model
        }, key, ct);

        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Suno 查询失败：{response.StatusCode} {MusicSunoCompliance.TranslateError(ParseErrorMessage(body))}");
        }

        var songs = ParseSongArray(body);
        var song = songs.FirstOrDefault(s => s.SongId == jobRef.SongId) ?? songs.FirstOrDefault();
        if (song is null)
        {
            return new MusicGenerationStatus(jobRef.SongId, false, true, 1, "not_found", "未找到 Suno 任务。", null);
        }

        var progress = song.Status switch
        {
            "pending" => 0.15,
            "processing" => ParseProgressPercent(song.Progress) ?? 0.55,
            "completed" => 1.0,
            "failed" => 1.0,
            _ => 0.25
        };

        return new MusicGenerationStatus(
            externalJobId,
            song.Status == "completed",
            song.Status == "failed",
            progress,
            song.Status,
            MusicSunoCompliance.TranslateError(song.ErrorMessage),
            song.AudioUrl);
    }

    public async Task<Stream> DownloadAudioAsync(
        string externalJobId,
        string? outputUrl,
        string? apiKey,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(outputUrl))
        {
            var status = await PollAsync(externalJobId, apiKey, ct);
            outputUrl = status.OutputUrl;
        }

        if (string.IsNullOrWhiteSpace(outputUrl))
        {
            throw new InvalidOperationException("Suno 任务尚未产出音频 URL。");
        }

        var client = _httpClientFactory.CreateClient(DownloadHttpClientName);
        var response = await client.GetAsync(outputUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStreamAsync(ct);
    }

    private static async Task<HttpResponseMessage> PostJsonAsync(
        HttpClient client,
        string baseUrl,
        string path,
        object payload,
        string apiKey,
        CancellationToken ct)
    {
        var url = $"{baseUrl.TrimEnd('/')}{path}";
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = JsonContent.Create(payload);
        return await client.SendAsync(request, ct);
    }

    private string ResolveApiKey(string? apiKey)
    {
        var key = !string.IsNullOrWhiteSpace(apiKey) ? apiKey : _options.SunoApiKey;
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new InvalidOperationException("未配置 Suno API Key。请在 appsettings Music:SunoApiKey 或音乐 Provider 配置中设置。");
        }

        return key;
    }

    private string ResolveBaseUrl(string? apiBaseUrl) =>
        !string.IsNullOrWhiteSpace(apiBaseUrl) ? apiBaseUrl.Trim().TrimEnd('/')
        : _options.SunoApiBaseUrl.Trim().TrimEnd('/');

    private string ResolveModel(string? modelName) =>
        MusicSunoCompliance.NormalizeModel(
            !string.IsNullOrWhiteSpace(modelName) ? modelName.Trim() : _options.SunoModel,
            _options.SunoModel);

    private static string BuildStyleTags(MusicGenerationRequest request)
    {
        var tags = request.StylePrompt?.Trim();
        if (string.IsNullOrWhiteSpace(tags))
        {
            return "pop, melodic, emotional";
        }

        return tags.Contains(',') ? tags : tags.Replace('，', ',');
    }

    private static string BuildDescription(MusicGenerationRequest request)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(request.StylePrompt))
        {
            parts.Add(request.StylePrompt.Trim());
        }

        if (!string.IsNullOrWhiteSpace(request.SongTitle))
        {
            parts.Add($"title mood: {request.SongTitle.Trim()}");
        }

        return parts.Count > 0 ? string.Join(". ", parts) : "instrumental cinematic background music";
    }

    private static string SerializeJobRef(string songId, string model, string baseUrl) =>
        JsonSerializer.Serialize(new SunoJobRef(songId, model, baseUrl));

    private static List<SunoSongItem> ParseSongArray(string body)
    {
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.ValueKind == JsonValueKind.Object)
        {
            if (doc.RootElement.TryGetProperty("success", out var successEl)
                && successEl.ValueKind == JsonValueKind.False)
            {
                throw new InvalidOperationException(MusicSunoCompliance.TranslateError(ParseErrorMessage(body)));
            }

            return [];
        }

        if (doc.RootElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var list = new List<SunoSongItem>();
        foreach (var el in doc.RootElement.EnumerateArray())
        {
            list.Add(new SunoSongItem(
                el.GetProperty("song_id").GetString() ?? "",
                el.TryGetProperty("status", out var st) ? st.GetString() ?? "pending" : "pending",
                el.TryGetProperty("progress", out var pr) ? pr.ToString() : null,
                el.TryGetProperty("audio_url", out var au) && au.ValueKind == JsonValueKind.String ? au.GetString() : null,
                el.TryGetProperty("error_message", out var er) && er.ValueKind == JsonValueKind.String ? er.GetString() : null));
        }

        return list.Where(x => !string.IsNullOrWhiteSpace(x.SongId)).ToList();
    }

    private static string ParseErrorMessage(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("message", out var msg))
            {
                return msg.GetString() ?? body;
            }
        }
        catch
        {
            /* ignore */
        }

        return body;
    }

    private static double? ParseProgressPercent(string? progress)
    {
        if (string.IsNullOrWhiteSpace(progress)) return null;
        var digits = new string(progress.Where(c => char.IsDigit(c) || c == '.').ToArray());
        return double.TryParse(digits, out var value) ? value / 100.0 : null;
    }

    private sealed record SunoSongItem(
        string SongId,
        string Status,
        string? Progress,
        string? AudioUrl,
        string? ErrorMessage);
}
