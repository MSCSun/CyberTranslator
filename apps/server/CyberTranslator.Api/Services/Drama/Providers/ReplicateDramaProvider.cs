using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Drama.Providers;

/// <summary>Replicate 图/视频 Provider（阶段 C 占位，需配置 API Key）。</summary>
public sealed class ReplicateDramaProvider : IDramaVideoProvider
{
    private readonly DramaOptions _options;
    private readonly ILogger<ReplicateDramaProvider> _logger;

    public ReplicateDramaProvider(IOptions<DramaOptions> options, ILogger<ReplicateDramaProvider> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public string ProviderName => "Replicate";

    public Task<DramaAssetHandle> GenerateKeyframeAsync(DramaShotRequest request, string? apiKey, CancellationToken ct)
    {
        _ = (request, apiKey, ct);
        return Task.FromException<DramaAssetHandle>(new InvalidOperationException(
            "Replicate 漫剧 Provider 尚未实现。请改用 HyunAPI 或即梦，或显式选择 Demo 做联调。"));
    }

    public Task<DramaClipHandle> GenerateClipAsync(
        DramaShotRequest request,
        string? apiKey,
        string? keyframePath,
        CancellationToken ct)
    {
        _ = (request, apiKey, keyframePath, ct);
        return Task.FromException<DramaClipHandle>(new InvalidOperationException(
            "Replicate 漫剧视频尚未实现。请改用 HyunAPI 或即梦。"));
    }

    public Task<DramaGenerationStatus> PollAsync(string externalJobId, string? apiKey, CancellationToken ct) =>
        Task.FromResult(new DramaGenerationStatus(externalJobId, true, false, 1, "completed", null, null));

    public Task<Stream> DownloadAsync(string url, CancellationToken ct)
    {
        if (File.Exists(url)) return Task.FromResult<Stream>(File.OpenRead(url));
        throw new InvalidOperationException("Replicate Provider 下载尚未实现。");
    }
}
