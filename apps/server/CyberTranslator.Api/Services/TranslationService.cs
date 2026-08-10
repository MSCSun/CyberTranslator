using CyberTranslator.Core.Models;
using CyberTranslator.Core.Llm;
using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services;

public interface ITranslationService
{
    IAsyncEnumerable<string> TranslateStreamAsync(Guid userId, TranslateRequest request, CancellationToken cancellationToken);
    Task<PagedResult<TranslationRecord>> GetHistoryAsync(Guid userId, TranslationHistoryQuery query);
    Task<PagedResult<TranslationRecord>> GetFavoritesAsync(Guid userId, TranslationHistoryQuery query);
    Task<bool> SetFavoriteAsync(Guid userId, Guid id, bool isFavorite);
    Task<IReadOnlyList<SimilarTranslationResult>> SearchSimilarAsync(Guid userId, SimilarTranslationRequest request, CancellationToken cancellationToken);
}

public sealed class TranslationService : ITranslationService
{
    private readonly ModelRouter _router;
    private readonly IOllamaClient _ollama;
    private readonly IQdrantClient _qdrant;
    private readonly ITranslationRecordStore _records;

    public TranslationService(
        ModelRouter router,
        IOllamaClient ollama,
        IQdrantClient qdrant,
        ITranslationRecordStore records)
    {
        _router = router;
        _ollama = ollama;
        _qdrant = qdrant;
        _records = records;
    }

    public async IAsyncEnumerable<string> TranslateStreamAsync(
        Guid userId,
        TranslateRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var translated = new System.Text.StringBuilder();
        var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.Translation, cancellationToken);
        var prompt = BuildTranslationPrompt(request.SourceText, request.SourceLang, request.TargetLang);
        var ollamaModel = string.IsNullOrWhiteSpace(request.ModelName) ? resolved.ModelName : request.ModelName;

        await foreach (var chunk in resolved.Client.StreamAsync(
                           prompt,
                           cancellationToken,
                           resolved.IsRemote ? null : ollamaModel))
        {
            translated.Append(chunk);
            yield return chunk;
        }

        var recordId = Guid.NewGuid();
        var vectorId = recordId.ToString();
        var modelLabel = resolved.IsRemote
            ? $"{resolved.ProviderName}/{resolved.ModelName}"
            : ollamaModel;
        var record = new TranslationRecord(
            recordId,
            userId,
            request.SourceText,
            translated.ToString(),
            request.SourceLang,
            request.TargetLang,
            modelLabel,
            vectorId,
            EstimateQualityScore(request.SourceText, translated.ToString()),
            false,
            DateTimeOffset.UtcNow);

        await _records.AddAsync(record);

        try
        {
            var vector = await _ollama.EmbedAsync(request.SourceText, cancellationToken);
            await _qdrant.UpsertTranslationAsync(record, vector, cancellationToken);
        }
        catch
        {
        }
    }

    public Task<PagedResult<TranslationRecord>> GetHistoryAsync(Guid userId, TranslationHistoryQuery query)
    {
        return _records.SearchAsync(userId, query);
    }

    public Task<PagedResult<TranslationRecord>> GetFavoritesAsync(Guid userId, TranslationHistoryQuery query)
    {
        return _records.SearchFavoritesAsync(userId, query);
    }

    public Task<bool> SetFavoriteAsync(Guid userId, Guid id, bool isFavorite)
    {
        return _records.SetFavoriteAsync(userId, id, isFavorite);
    }

    public async Task<IReadOnlyList<SimilarTranslationResult>> SearchSimilarAsync(
        Guid userId,
        SimilarTranslationRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.SourceText))
        {
            return Array.Empty<SimilarTranslationResult>();
        }

        try
        {
            var vector = await _ollama.EmbedAsync(request.SourceText, cancellationToken);
            return await _qdrant.SearchAsync(userId, request.SourceLang, request.TargetLang, vector, request.TopK, cancellationToken);
        }
        catch
        {
            return Array.Empty<SimilarTranslationResult>();
        }
    }

    private static string BuildTranslationPrompt(string sourceText, string sourceLang, string targetLang) =>
        $"""
你是专业翻译引擎。请将下面文本从 {sourceLang} 翻译为 {targetLang}。
要求：只输出译文，不解释，不添加额外说明；保留专有名词、数字、格式与换行。

文本：
{sourceText}
""";

    private static double EstimateQualityScore(string sourceText, string translatedText)
    {
        if (string.IsNullOrWhiteSpace(translatedText))
        {
            return 0;
        }

        var ratio = Math.Min(translatedText.Length / Math.Max(sourceText.Length, 1.0), 2.0);
        return Math.Round(Math.Clamp(0.72 + ratio * 0.1, 0.7, 0.96), 2);
    }
}
