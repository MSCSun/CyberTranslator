using CyberTranslator.Core.Llm;

namespace CyberTranslator.Api.Services;

public interface IOllamaClient : IEmbeddingClient
{
    IAsyncEnumerable<string> GenerateTranslationAsync(
        string sourceText,
        string sourceLang,
        string targetLang,
        string? modelName,
        CancellationToken cancellationToken);
}
