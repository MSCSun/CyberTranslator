using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Api.Services.Music.Providers;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Music;

public sealed record SunoTimelineLine(string Text, double StartSeconds, double EndSeconds);

public sealed record SunoTimelineWord(string Word, double StartSeconds, double EndSeconds);

public sealed record SunoLyricsTimelineResult(
    IReadOnlyList<SunoTimelineLine> Lines,
    IReadOnlyList<SunoTimelineWord> Words,
    double? DurationSeconds);

public interface ISunoLyricsTimelineClient
{
    Task<SunoLyricsTimelineResult?> FetchAsync(
        string externalJobId,
        string? apiKey,
        CancellationToken ct);
}

public sealed class SunoLyricsTimelineClient : ISunoLyricsTimelineClient
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MusicOptions _options;
    private readonly ILogger<SunoLyricsTimelineClient> _logger;

    public SunoLyricsTimelineClient(
        IHttpClientFactory httpClientFactory,
        IOptions<MusicOptions> options,
        ILogger<SunoLyricsTimelineClient> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<SunoLyricsTimelineResult?> FetchAsync(
        string externalJobId,
        string? apiKey,
        CancellationToken ct)
    {
        var key = ResolveApiKey(apiKey);
        if (string.IsNullOrWhiteSpace(key)) return null;

        var jobRef = SunoJobRef.Parse(externalJobId);
        if (string.IsNullOrWhiteSpace(jobRef.SongId) || jobRef.SongId.StartsWith("pending:", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var client = _httpClientFactory.CreateClient(nameof(SunoMusicProvider));
        var url = $"{jobRef.BaseUrl.TrimEnd('/')}/api/lyrics/timeline";
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        request.Content = JsonContent.Create(new
        {
            song_id = jobRef.SongId,
            model = jobRef.Model
        });

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Suno lyrics timeline request failed for {SongId}", jobRef.SongId);
            return null;
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "Suno lyrics timeline HTTP {Status} for {SongId}: {Body}",
                response.StatusCode,
                jobRef.SongId,
                body.Length > 200 ? body[..200] : body);
            return null;
        }

        return ParseResponse(body);
    }

    private string? ResolveApiKey(string? apiKey) =>
        !string.IsNullOrWhiteSpace(apiKey) ? apiKey.Trim()
        : !string.IsNullOrWhiteSpace(_options.SunoApiKey) ? _options.SunoApiKey.Trim()
        : null;

    internal static SunoLyricsTimelineResult? ParseResponse(string body)
    {
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        if (root.ValueKind == JsonValueKind.Array)
        {
            var words = ParseWordArray(root);
            return words.Count > 0
                ? new SunoLyricsTimelineResult([], words, null)
                : null;
        }

        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (root.TryGetProperty("success", out var successEl)
            && successEl.ValueKind == JsonValueKind.False)
        {
            return null;
        }

        double? duration = null;
        if (root.TryGetProperty("duration", out var durationEl) && durationEl.TryGetDouble(out var durationValue))
        {
            duration = durationValue;
        }

        if (root.TryGetProperty("lyrics", out var lyricsEl) && lyricsEl.ValueKind == JsonValueKind.Array)
        {
            var lines = ParseLineArray(lyricsEl);
            if (lines.Count > 0)
            {
                return new SunoLyricsTimelineResult(lines, [], duration);
            }
        }

        if (root.TryGetProperty("alignedWords", out var alignedEl) && alignedEl.ValueKind == JsonValueKind.Array)
        {
            var words = ParseWordArray(alignedEl);
            if (words.Count > 0)
            {
                return new SunoLyricsTimelineResult([], words, duration);
            }
        }

        if (root.TryGetProperty("data", out var dataEl) && dataEl.ValueKind == JsonValueKind.Object)
        {
            return ParseResponse(dataEl.GetRawText());
        }

        return null;
    }

    private static List<SunoTimelineLine> ParseLineArray(JsonElement array)
    {
        var lines = new List<SunoTimelineLine>();
        foreach (var el in array.EnumerateArray())
        {
            var text = ReadString(el, "text") ?? ReadString(el, "word") ?? string.Empty;
            var start = ReadDouble(el, "start_time") ?? ReadDouble(el, "start_s") ?? ReadDouble(el, "startS") ?? 0;
            var end = ReadDouble(el, "end_time") ?? ReadDouble(el, "end_s") ?? ReadDouble(el, "endS") ?? start;
            lines.Add(new SunoTimelineLine(text, start, end));
        }

        return lines;
    }

    private static List<SunoTimelineWord> ParseWordArray(JsonElement array)
    {
        var words = new List<SunoTimelineWord>();
        foreach (var el in array.EnumerateArray())
        {
            var word = ReadString(el, "word") ?? ReadString(el, "text") ?? string.Empty;
            var start = ReadDouble(el, "start_s") ?? ReadDouble(el, "startS") ?? ReadDouble(el, "start_time") ?? 0;
            var end = ReadDouble(el, "end_s") ?? ReadDouble(el, "endS") ?? ReadDouble(el, "end_time") ?? start;
            words.Add(new SunoTimelineWord(word, start, end));
        }

        return words;
    }

    private static string? ReadString(JsonElement el, string name) =>
        el.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static double? ReadDouble(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var value)) return null;
        return value.ValueKind switch
        {
            JsonValueKind.Number => value.GetDouble(),
            JsonValueKind.String when double.TryParse(value.GetString(), out var parsed) => parsed,
            _ => null
        };
    }
}
