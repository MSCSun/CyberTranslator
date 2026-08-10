using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services.Music;

public interface IMusicProvider
{
    string ProviderName { get; }

    Task<MusicGenerationHandle> SubmitAsync(MusicGenerationRequest request, string? apiKey, CancellationToken ct);

    Task<MusicGenerationStatus> PollAsync(string externalJobId, string? apiKey, CancellationToken ct);

    Task<Stream> DownloadAudioAsync(string externalJobId, string? outputUrl, string? apiKey, CancellationToken ct);
}
