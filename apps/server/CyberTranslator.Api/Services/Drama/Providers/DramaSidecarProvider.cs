using System.Net.Http.Json;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Drama.Providers;

/// <summary>本地 Sidecar（ComfyUI/FFmpeg 流水线）占位 Provider。</summary>
public sealed class DramaSidecarProvider : IDramaVideoProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly DramaOptions _options;
    private readonly ILogger<DramaSidecarProvider> _logger;

    public DramaSidecarProvider(
        IHttpClientFactory httpClientFactory,
        IOptions<DramaOptions> options,
        ILogger<DramaSidecarProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public string ProviderName => "Sidecar";

    public async Task<DramaAssetHandle> GenerateKeyframeAsync(DramaShotRequest request, string? apiKey, CancellationToken ct)
    {
        try
        {
            var client = _httpClientFactory.CreateClient(nameof(DramaSidecarProvider));
            var response = await client.PostAsJsonAsync($"{_options.DramaSidecarUrl.TrimEnd('/')}/keyframe", new
            {
                prompt = request.VisualPrompt,
                index = request.ShotIndex
            }, ct);
            if (response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadFromJsonAsync<SidecarResponse>(cancellationToken: ct);
                if (!string.IsNullOrWhiteSpace(body?.Path))
                {
                    return new DramaAssetHandle(body.JobId ?? Guid.NewGuid().ToString("N"), ProviderName, body.Path);
                }
            }

            var err = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException(
                $"Sidecar 出图失败 {(int)response.StatusCode}：{err[..Math.Min(200, err.Length)]}");
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Sidecar keyframe failed");
            throw new InvalidOperationException(
                $"Sidecar 不可用（{_options.DramaSidecarUrl}）。请启动本地流水线，或改用 HyunAPI / 即梦 Provider。", ex);
        }
    }

    public Task<DramaClipHandle> GenerateClipAsync(
        DramaShotRequest request,
        string? apiKey,
        string? keyframePath,
        CancellationToken ct) =>
        GenerateKeyframeAsync(request, apiKey, ct)
            .ContinueWith(t => new DramaClipHandle(t.Result.ExternalJobId, ProviderName, t.Result.LocalPath), ct);

    public Task<DramaGenerationStatus> PollAsync(string externalJobId, string? apiKey, CancellationToken ct) =>
        Task.FromResult(new DramaGenerationStatus(externalJobId, true, false, 1, "completed", null, null));

    public Task<Stream> DownloadAsync(string url, CancellationToken ct)
    {
        if (File.Exists(url)) return Task.FromResult<Stream>(File.OpenRead(url));
        throw new InvalidOperationException("Sidecar 资产路径无效。");
    }

    private sealed record SidecarResponse(string? JobId, string? Path);
}
