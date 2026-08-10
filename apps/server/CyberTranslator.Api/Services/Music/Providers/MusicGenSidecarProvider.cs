using System.Net.Http.Json;
using System.Text.Json;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Music.Providers;

public sealed class MusicGenSidecarProvider : IMusicProvider
{
    private readonly HttpClient _httpClient;
    private readonly MusicOptions _options;
    private readonly ILogger<MusicGenSidecarProvider> _logger;

    public MusicGenSidecarProvider(
        IHttpClientFactory httpClientFactory,
        IOptions<MusicOptions> options,
        ILogger<MusicGenSidecarProvider> logger)
    {
        _httpClient = httpClientFactory.CreateClient(nameof(MusicGenSidecarProvider));
        _options = options.Value;
        _httpClient.BaseAddress = new Uri(_options.MusicGenSidecarUrl.TrimEnd('/') + "/");
        _httpClient.Timeout = TimeSpan.FromMinutes(15);
        _logger = logger;
    }

    public string ProviderName => "MusicGenSidecar";

    public async Task<MusicGenerationHandle> SubmitAsync(
        MusicGenerationRequest request,
        string? apiKey,
        CancellationToken ct)
    {
        var response = await _httpClient.PostAsJsonAsync("generate", new
        {
            prompt = request.StylePrompt,
            lyrics = request.Lyrics,
            duration_seconds = Math.Clamp(request.DurationSeconds, 5, _options.MaxDurationSeconds)
        }, ct);

        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"MusicGen Sidecar 提交失败：{response.StatusCode} {body}");
        }

        using var doc = JsonDocument.Parse(body);
        var id = doc.RootElement.GetProperty("job_id").GetString()
            ?? throw new InvalidOperationException("Sidecar 未返回 job_id。");
        return new MusicGenerationHandle(id, ProviderName);
    }

    public async Task<MusicGenerationStatus> PollAsync(string externalJobId, string? apiKey, CancellationToken ct)
    {
        var response = await _httpClient.GetAsync($"jobs/{externalJobId}", ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"MusicGen Sidecar 查询失败：{response.StatusCode} {body}");
        }

        using var doc = JsonDocument.Parse(body);
        var status = doc.RootElement.GetProperty("status").GetString() ?? "unknown";
        var progress = doc.RootElement.TryGetProperty("progress", out var p) ? p.GetDouble() : 0.5;
        var error = doc.RootElement.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String
            ? e.GetString()
            : null;
        var outputUrl = doc.RootElement.TryGetProperty("audio_url", out var u) && u.ValueKind == JsonValueKind.String
            ? u.GetString()
            : null;

        return new MusicGenerationStatus(
            externalJobId,
            status is "completed" or "succeeded",
            status is "failed" or "error",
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
        var response = await _httpClient.GetAsync($"jobs/{externalJobId}/audio", HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException($"MusicGen Sidecar 下载失败：{response.StatusCode} {body}");
        }

        return await response.Content.ReadAsStreamAsync(ct);
    }

    public async Task<bool> IsHealthyAsync(CancellationToken ct)
    {
        try
        {
            var response = await _httpClient.GetAsync("health", ct);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "MusicGen sidecar health check failed");
            return false;
        }
    }
}
