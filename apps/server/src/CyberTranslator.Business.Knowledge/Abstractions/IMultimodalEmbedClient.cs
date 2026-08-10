namespace CyberTranslator.Business.Knowledge.Abstractions;

public interface IMultimodalEmbedClient
{
    bool IsEnabled { get; }
    int VectorSize { get; }
    Task EnsureReadyAsync(CancellationToken ct);
    Task<float[]?> EmbedTextAsync(string text, CancellationToken ct);
    Task<float[]?> EmbedImageAsync(string imagePath, CancellationToken ct);
}
