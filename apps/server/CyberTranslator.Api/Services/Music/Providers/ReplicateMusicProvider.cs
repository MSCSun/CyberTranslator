using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Music.Providers;

public sealed class ReplicateMusicProvider : IMusicProvider
{
    private readonly HttpClient _httpClient;
    private readonly MusicOptions _options;
    private readonly ILogger<ReplicateMusicProvider> _logger;

    public ReplicateMusicProvider(
        IHttpClientFactory httpClientFactory,
        IOptions<MusicOptions> options,
        ILogger<ReplicateMusicProvider> logger)
    {
        _httpClient = httpClientFactory.CreateClient(nameof(ReplicateMusicProvider));
        _httpClient.BaseAddress = new Uri("https://api.replicate.com/");
        _httpClient.Timeout = TimeSpan.FromMinutes(10);
        _options = options.Value;
        _logger = logger;
    }

    public string ProviderName => "Replicate";

    public async Task<MusicGenerationHandle> SubmitAsync(
        MusicGenerationRequest request,
        string? apiKey,
        CancellationToken ct)
    {
        var key = ResolveApiKey(apiKey);
        var prompt = BuildPrompt(request);
        var duration = Math.Clamp(request.DurationSeconds, 5, _options.MaxDurationSeconds);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "v1/predictions");
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Token", key);
        httpRequest.Content = JsonContent.Create(new
        {
            version = ExtractVersion(_options.ReplicateModel),
            input = new
            {
                prompt,
                duration = duration,
                model_version = "stereo-large",
                output_format = "mp3",
                normalization_strategy = "peak"
            }
        });

        var response = await _httpClient.SendAsync(httpRequest, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Replicate 提交失败：{response.StatusCode} {body}");
        }

        using var doc = JsonDocument.Parse(body);
        var id = doc.RootElement.GetProperty("id").GetString()
            ?? throw new InvalidOperationException("Replicate 未返回任务 ID。");
        return new MusicGenerationHandle(id, ProviderName);
    }

    public async Task<MusicGenerationStatus> PollAsync(string externalJobId, string? apiKey, CancellationToken ct)
    {
        var key = ResolveApiKey(apiKey);
        using var httpRequest = new HttpRequestMessage(HttpMethod.Get, $"v1/predictions/{externalJobId}");
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Token", key);

        var response = await _httpClient.SendAsync(httpRequest, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Replicate 查询失败：{response.StatusCode} {body}");
        }

        using var doc = JsonDocument.Parse(body);
        var status = doc.RootElement.GetProperty("status").GetString() ?? "unknown";
        var progress = status switch
        {
            "starting" => 0.1,
            "processing" => 0.5,
            "succeeded" => 1.0,
            "failed" => 1.0,
            "canceled" => 1.0,
            _ => 0.2
        };

        string? outputUrl = null;
        if (doc.RootElement.TryGetProperty("output", out var outputEl) && outputEl.ValueKind == JsonValueKind.String)
        {
            outputUrl = outputEl.GetString();
        }

        var error = doc.RootElement.TryGetProperty("error", out var errorEl) && errorEl.ValueKind != JsonValueKind.Null
            ? errorEl.ToString()
            : null;

        return new MusicGenerationStatus(
            externalJobId,
            status is "succeeded",
            status is "failed" or "canceled",
            progress,
            status,
            error,
            outputUrl);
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
            throw new InvalidOperationException("Replicate 任务尚未产出音频 URL。");
        }

        var response = await _httpClient.GetAsync(outputUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStreamAsync(ct);
    }

    private string ResolveApiKey(string? apiKey)
    {
        var key = !string.IsNullOrWhiteSpace(apiKey) ? apiKey : _options.ReplicateApiKey;
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new InvalidOperationException("未配置 Replicate API Key。请在 appsettings 或音乐 Provider 配置中设置。");
        }

        return key;
    }

    private static string BuildPrompt(MusicGenerationRequest request)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(request.StylePrompt))
        {
            parts.Add(request.StylePrompt.Trim());
        }

        if (!string.IsNullOrWhiteSpace(request.Lyrics))
        {
            parts.Add($"lyrics mood: {request.Lyrics.Trim()}");
        }

        return parts.Count > 0 ? string.Join(". ", parts) : "instrumental cinematic background music";
    }

    private static string ExtractVersion(string modelRef)
    {
        var idx = modelRef.IndexOf(':');
        return idx >= 0 ? modelRef[(idx + 1)..] : modelRef;
    }
}
