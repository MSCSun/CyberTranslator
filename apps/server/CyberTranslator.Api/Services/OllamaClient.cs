using CyberTranslator.Core.Llm;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services;

public sealed class OllamaClient : IOllamaClient
{
    private readonly HttpClient _httpClient;
    private readonly OllamaOptions _options;

    public OllamaClient(IHttpClientFactory httpClientFactory, IOptions<OllamaOptions> options)
    {
        _httpClient = httpClientFactory.CreateClient();
        _options = options.Value;
        _httpClient.BaseAddress = new Uri(_options.BaseUrl);
    }

    public async IAsyncEnumerable<string> GenerateTranslationAsync(
        string sourceText,
        string sourceLang,
        string targetLang,
        string? modelName,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var prompt = $"""
你是专业翻译引擎。请将下面文本从 {sourceLang} 翻译为 {targetLang}。
要求：只输出译文，不解释，不添加额外说明；保留专有名词、数字、格式与换行。

文本：
{sourceText}
""";

        var request = new
        {
            model = string.IsNullOrWhiteSpace(modelName) ? _options.DefaultModel : modelName,
            prompt,
            stream = true
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/generate")
        {
            Content = JsonContent.Create(request)
        };
        using var response = await _httpClient.SendAsync(
            httpRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        while (!reader.EndOfStream && !cancellationToken.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            using var document = JsonDocument.Parse(line);
            if (document.RootElement.TryGetProperty("response", out var responseElement))
            {
                var chunk = responseElement.GetString();
                if (!string.IsNullOrEmpty(chunk))
                {
                    yield return chunk;
                }
            }
        }
    }

    public async Task<IReadOnlyList<string>> GetModelsAsync(CancellationToken cancellationToken)
    {
        using var response = await _httpClient.GetAsync("/api/tags", cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));

        if (!document.RootElement.TryGetProperty("models", out var models))
        {
            return Array.Empty<string>();
        }

        return models.EnumerateArray()
            .Select(x => x.GetProperty("name").GetString())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Cast<string>()
            .ToList();
    }

    public async Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken)
    {
        var response = await _httpClient.PostAsJsonAsync("/api/embeddings", new
        {
            model = _options.EmbeddingModel,
            prompt = text
        }, cancellationToken);

        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.GetProperty("embedding").EnumerateArray().Select(x => x.GetSingle()).ToArray();
    }
}
