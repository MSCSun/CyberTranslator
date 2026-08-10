namespace CyberTranslator.Core.Llm;

public interface IEmbeddingClient
{
    Task<float[]> EmbedAsync(string text, CancellationToken ct);
    Task<IReadOnlyList<string>> GetModelsAsync(CancellationToken ct);
}
