using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services.Drama.Providers;

public interface IDramaVideoProvider
{
    string ProviderName { get; }

    Task<DramaAssetHandle> GenerateKeyframeAsync(DramaShotRequest request, string? apiKey, CancellationToken ct);

    Task<DramaClipHandle> GenerateClipAsync(DramaShotRequest request, string? apiKey, string? keyframePath, CancellationToken ct);

    Task<DramaGenerationStatus> PollAsync(string externalJobId, string? apiKey, CancellationToken ct);

    Task<Stream> DownloadAsync(string url, CancellationToken ct);
}
