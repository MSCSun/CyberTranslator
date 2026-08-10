using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using CyberTranslator.Api.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services;

/// <summary>
/// Ollama LLM 客户端 —— 封装对本地 Ollama /api/generate 的 HTTP 调用。
/// </summary>
public sealed class OllamaLLMClient : ILLMClient
{
    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private readonly string _defaultModel;
    private readonly ILogger<OllamaLLMClient> _logger;

    public OllamaLLMClient(
        IHttpClientFactory httpClientFactory,
        IOptions<OllamaOptions> options,
        ILogger<OllamaLLMClient> logger)
    {
        _httpClient = httpClientFactory.CreateClient();
        _httpClient.Timeout = TimeSpan.FromMinutes(10);
        _baseUrl = options.Value.BaseUrl.TrimEnd('/');
        _defaultModel = options.Value.DefaultModel;
        _logger = logger;
    }

    public Task<string> SendAsync(
        string prompt,
        bool jsonMode,
        CancellationToken ct,
        string? model = null,
        double? temperature = null,
        int? maxTokens = null)
        => HttpRetryHelper.WithRetryAsync(
            () => SendOnceAsync(prompt, jsonMode, ct, model, temperature, maxTokens),
            maxAttempts: 3,
            ct,
            _logger,
            "Ollama generate");

    private async Task<string> SendOnceAsync(
        string prompt, bool jsonMode, CancellationToken ct, string? model, double? temperature, int? maxTokens)
    {
        var options = new Dictionary<string, object> { ["temperature"] = temperature ?? 0.7 };
        if (maxTokens is > 0)
            options["num_predict"] = maxTokens.Value;

        var request = new Dictionary<string, object?>
        {
            ["model"] = model ?? _defaultModel,
            ["prompt"] = prompt,
            ["stream"] = false,
            ["format"] = jsonMode ? "json" : null,
            ["options"] = options
        };

        var url = $"{_baseUrl}/api/generate";
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(request)
        };
        httpRequest.Headers.ConnectionClose = true;

        var response = await _httpClient.SendAsync(httpRequest, ct);
        await EnsureSuccessAsync(response, model ?? _defaultModel, ct);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return doc.RootElement.GetProperty("response").GetString() ?? string.Empty;
    }

    public async IAsyncEnumerable<string> StreamAsync(
        string prompt,
        [EnumeratorCancellation] CancellationToken ct,
        string? model = null,
        bool jsonMode = false,
        double? temperature = null,
        int? maxTokens = null)
    {
        var options = new Dictionary<string, object> { ["temperature"] = temperature ?? 0.7 };
        if (maxTokens is > 0)
            options["num_predict"] = maxTokens.Value;

        var request = new Dictionary<string, object>
        {
            ["model"] = model ?? _defaultModel,
            ["prompt"] = prompt,
            ["stream"] = true,
            ["options"] = options
        };
        if (jsonMode) request["format"] = "json";

        var url = $"{_baseUrl}/api/generate";
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(request)
        };
        httpRequest.Headers.ConnectionClose = true;
        // ResponseHeadersRead：否则会等整段生成完才开始 yield，前端看起来像「一次性返回」
        using var response = await _httpClient.SendAsync(
            httpRequest, HttpCompletionOption.ResponseHeadersRead, ct);
        await EnsureSuccessAsync(response, model ?? _defaultModel, ct);

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        while (!reader.EndOfStream && !ct.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(ct);
            if (string.IsNullOrWhiteSpace(line)) continue;

            using var doc = JsonDocument.Parse(line);
            if (doc.RootElement.TryGetProperty("response", out var resp))
            {
                var chunk = resp.GetString();
                if (!string.IsNullOrEmpty(chunk)) yield return chunk;
            }
        }
    }

    public Task<string> SendWithImagesAsync(
        string prompt,
        IReadOnlyList<VisionImageInput> images,
        CancellationToken ct,
        string? model = null,
        double? temperature = null,
        int? maxTokens = null)
    {
        if (images is null || images.Count == 0)
            throw new ArgumentException("至少需要一张图片。", nameof(images));

        return HttpRetryHelper.WithRetryAsync(
            () => SendWithImagesOnceAsync(prompt, images, ct, model, temperature, maxTokens),
            maxAttempts: 3,
            ct,
            _logger,
            "Ollama vision chat");
    }

    private async Task<string> SendWithImagesOnceAsync(
        string prompt,
        IReadOnlyList<VisionImageInput> images,
        CancellationToken ct,
        string? model,
        double? temperature,
        int? maxTokens)
    {
        var options = new Dictionary<string, object> { ["temperature"] = temperature ?? 0.2 };
        if (maxTokens is > 0)
            options["num_predict"] = maxTokens.Value;

        var imageB64 = images.Select(i => Convert.ToBase64String(i.Bytes)).ToList();
        var messages = new List<Dictionary<string, object?>>
        {
            new()
            {
                ["role"] = "user",
                ["content"] = prompt,
                ["images"] = imageB64
            }
        };
        var request = new Dictionary<string, object?>
        {
            ["model"] = model ?? _defaultModel,
            ["stream"] = false,
            ["options"] = options,
            ["messages"] = messages
        };

        var url = $"{_baseUrl}/api/chat";
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(request)
        };
        httpRequest.Headers.ConnectionClose = true;

        var response = await _httpClient.SendAsync(httpRequest, ct);
        await EnsureSuccessAsync(response, model ?? _defaultModel, ct);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        if (doc.RootElement.TryGetProperty("message", out var msg)
            && msg.TryGetProperty("content", out var content))
        {
            return content.GetString() ?? string.Empty;
        }

        return string.Empty;
    }

    private async Task EnsureSuccessAsync(HttpResponseMessage response, string model, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;

        var body = await response.Content.ReadAsStringAsync(ct);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            throw new InvalidOperationException(
                $"Ollama 请求返回 404。请确认本机已安装并可用视觉模型 `{model}`（如 llava / qwen2.5vl），可执行：ollama pull {model}。原始响应：{body}");
        }

        throw new InvalidOperationException(
            $"Ollama 请求失败：HTTP {(int)response.StatusCode} {response.ReasonPhrase}。原始响应：{body}");
    }
}
