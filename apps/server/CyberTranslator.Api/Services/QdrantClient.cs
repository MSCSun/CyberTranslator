using CyberTranslator.Core.Models;
using CyberTranslator.Core.Options;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services;

public interface IQdrantClient
{
    Task UpsertTranslationAsync(TranslationRecord record, float[] vector, CancellationToken cancellationToken);
    Task<IReadOnlyList<SimilarTranslationResult>> SearchAsync(Guid userId, string sourceLang, string targetLang, float[] vector, int topK, CancellationToken cancellationToken);
}

public sealed class QdrantClient : IQdrantClient
{
    private readonly HttpClient _httpClient;
    private readonly QdrantOptions _options;

    public QdrantClient(IHttpClientFactory httpClientFactory, IOptions<QdrantOptions> options)
    {
        _httpClient = httpClientFactory.CreateClient();
        _options = options.Value;
        _httpClient.BaseAddress = new Uri(_options.BaseUrl);
    }

    public async Task UpsertTranslationAsync(TranslationRecord record, float[] vector, CancellationToken cancellationToken)
    {
        if (vector.Length != _options.VectorSize)
        {
            return;
        }

        var payload = new
        {
            points = new[]
            {
                new
                {
                    id = record.VectorId ?? record.Id.ToString(),
                    vector,
                    payload = new
                    {
                        user_id = record.UserId.ToString(),
                        record_id = record.Id.ToString(),
                        source_text = record.SourceText,
                        translated_text = record.TranslatedText,
                        source_lang = record.SourceLang,
                        target_lang = record.TargetLang,
                        model_name = record.ModelName,
                        timestamp = record.CreatedAt.UtcDateTime
                    }
                }
            }
        };

        var response = await _httpClient.PutAsJsonAsync($"/collections/{_options.Collection}/points?wait=true", payload, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task<IReadOnlyList<SimilarTranslationResult>> SearchAsync(Guid userId, string sourceLang, string targetLang, float[] vector, int topK, CancellationToken cancellationToken)
    {
        if (vector.Length != _options.VectorSize)
        {
            return Array.Empty<SimilarTranslationResult>();
        }

        var request = new
        {
            vector,
            limit = Math.Clamp(topK, 1, 20),
            with_payload = true,
            score_threshold = _options.ScoreThreshold,
            filter = new
            {
                must = new object[]
                {
                    MatchKeyword("user_id", userId.ToString()),
                    MatchKeyword("source_lang", sourceLang),
                    MatchKeyword("target_lang", targetLang)
                }
            }
        };

        var response = await _httpClient.PostAsJsonAsync($"/collections/{_options.Collection}/points/search", request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return Array.Empty<SimilarTranslationResult>();
        }

        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        if (!document.RootElement.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<SimilarTranslationResult>();
        }

        var items = new List<SimilarTranslationResult>();
        foreach (var item in result.EnumerateArray())
        {
            if (!item.TryGetProperty("payload", out var payload))
            {
                continue;
            }

            var recordIdText = GetString(payload, "record_id");
            if (!Guid.TryParse(recordIdText, out var recordId))
            {
                continue;
            }

            var score = item.TryGetProperty("score", out var scoreElement) ? scoreElement.GetDouble() : 0;
            items.Add(new SimilarTranslationResult(
                recordId,
                GetString(payload, "source_text"),
                GetString(payload, "translated_text"),
                Math.Round(score, 4)));
        }

        return items;
    }

    private static object MatchKeyword(string key, string value)
    {
        return new
        {
            key,
            match = new
            {
                value
            }
        };
    }

    private static string GetString(JsonElement payload, string propertyName)
    {
        return payload.TryGetProperty(propertyName, out var value) ? value.GetString() ?? string.Empty : string.Empty;
    }
}
