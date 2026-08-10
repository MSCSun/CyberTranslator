using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Abstractions;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Business.Knowledge.Services;

public sealed class MultimodalEmbedClient : IMultimodalEmbedClient
{
    private readonly HttpClient _http;
    private readonly KnowledgeMultimodalEmbedOptions _options;
    private readonly ILogger<MultimodalEmbedClient> _logger;

    public MultimodalEmbedClient(
        IHttpClientFactory httpClientFactory,
        IOptions<KnowledgeOptions> knowledge,
        ILogger<MultimodalEmbedClient> logger)
    {
        _options = knowledge.Value.MultimodalEmbed;
        _logger = logger;
        _http = httpClientFactory.CreateClient(nameof(MultimodalEmbedClient));
        _http.Timeout = TimeSpan.FromSeconds(Math.Max(30, _options.TimeoutSeconds));
        if (!string.IsNullOrWhiteSpace(_options.BaseUrl))
            _http.BaseAddress = new Uri(_options.BaseUrl.TrimEnd('/') + "/");
        if (!string.IsNullOrWhiteSpace(_options.ApiKey))
            _http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _options.ApiKey);
    }

    public bool IsEnabled =>
        _options.Enabled
        && !string.IsNullOrWhiteSpace(_options.BaseUrl)
        && !string.IsNullOrWhiteSpace(_options.Model);

    public int VectorSize => Math.Max(1, _options.VectorSize);

    public Task EnsureReadyAsync(CancellationToken ct) => Task.CompletedTask;

    public async Task<float[]?> EmbedTextAsync(string text, CancellationToken ct)
    {
        if (!IsEnabled || string.IsNullOrWhiteSpace(text))
            return null;

        try
        {
            var provider = (_options.Provider ?? "Ollama").Trim();
            if (provider.Equals("OpenAICompatible", StringComparison.OrdinalIgnoreCase))
                return await EmbedOpenAiCompatibleAsync(text, null, ct);
            return await EmbedOllamaAsync(text, null, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Multimodal text embed failed");
            return null;
        }
    }

    public async Task<float[]?> EmbedImageAsync(string imagePath, CancellationToken ct)
    {
        if (!IsEnabled || string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
            return null;

        try
        {
            var bytes = await File.ReadAllBytesAsync(imagePath, ct);
            var b64 = Convert.ToBase64String(bytes);
            var provider = (_options.Provider ?? "Ollama").Trim();
            if (provider.Equals("OpenAICompatible", StringComparison.OrdinalIgnoreCase))
                return await EmbedOpenAiCompatibleAsync(null, b64, ct);
            return await EmbedOllamaAsync($"image:{Path.GetFileName(imagePath)}", b64, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Multimodal image embed failed for {Path}", imagePath);
            return null;
        }
    }

    private async Task<float[]?> EmbedOllamaAsync(string? text, string? imageB64, CancellationToken ct)
    {
        object body;
        if (!string.IsNullOrWhiteSpace(imageB64))
        {
            body = new
            {
                model = _options.Model,
                prompt = string.IsNullOrWhiteSpace(text) ? "describe" : text,
                images = new[] { imageB64 }
            };
        }
        else
        {
            body = new { model = _options.Model, prompt = text };
        }

        using var response = await _http.PostAsJsonAsync("api/embeddings", body, ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Ollama multimodal embed HTTP {Status}", response.StatusCode);
            return null;
        }

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        if (!doc.RootElement.TryGetProperty("embedding", out var emb) || emb.ValueKind != JsonValueKind.Array)
            return null;

        var list = new List<float>();
        foreach (var v in emb.EnumerateArray())
            list.Add((float)v.GetDouble());
        return NormalizeSize(list);
    }

    private async Task<float[]?> EmbedOpenAiCompatibleAsync(string? text, string? imageB64, CancellationToken ct)
    {
        object input;
        if (!string.IsNullOrWhiteSpace(imageB64))
        {
            input = new object[]
            {
                new
                {
                    type = "image_url",
                    image_url = new { url = $"data:image/jpeg;base64,{imageB64}" }
                }
            };
            if (!string.IsNullOrWhiteSpace(text))
            {
                input = new object[]
                {
                    new { type = "text", text },
                    new
                    {
                        type = "image_url",
                        image_url = new { url = $"data:image/jpeg;base64,{imageB64}" }
                    }
                };
            }
        }
        else
        {
            input = text ?? "";
        }

        var body = new { model = _options.Model, input };
        using var response = await _http.PostAsJsonAsync("v1/embeddings", body, ct);
        if (!response.IsSuccessStatusCode)
        {
            // 部分兼容服务使用 /embeddings
            response.Dispose();
            using var retry = await _http.PostAsJsonAsync("embeddings", body, ct);
            if (!retry.IsSuccessStatusCode)
            {
                _logger.LogWarning("OpenAI-compatible multimodal embed HTTP {Status}", retry.StatusCode);
                return null;
            }
            return await ReadOpenAiEmbeddingAsync(retry, ct);
        }

        return await ReadOpenAiEmbeddingAsync(response, ct);
    }

    private async Task<float[]?> ReadOpenAiEmbeddingAsync(HttpResponseMessage response, CancellationToken ct)
    {
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
            return null;
        var first = data.EnumerateArray().FirstOrDefault();
        if (first.ValueKind == JsonValueKind.Undefined) return null;
        if (!first.TryGetProperty("embedding", out var emb) || emb.ValueKind != JsonValueKind.Array)
            return null;
        var list = new List<float>();
        foreach (var v in emb.EnumerateArray())
            list.Add((float)v.GetDouble());
        return NormalizeSize(list);
    }

    private float[]? NormalizeSize(List<float> list)
    {
        if (list.Count == 0) return null;
        if (list.Count == VectorSize) return list.ToArray();
        if (list.Count > VectorSize)
            return list.Take(VectorSize).ToArray();
        // pad
        var arr = new float[VectorSize];
        list.CopyTo(arr);
        return arr;
    }
}
