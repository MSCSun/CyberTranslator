using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CyberTranslator.Api.Services;

/// <summary>
/// OpenAI 兼容 API 客户端（帮助类）。
/// 支持 DeepSeek、OpenAI 及任何兼容 chat/completions 端点的远程大模型。
/// 支持流式（SSE）和非流式两种模式。
/// 支持 DeepSeek thinking / reasoning_effort（推理模式）。
/// 
/// 使用方式：
/// <code>
/// var client = new OpenAIChatClient("https://api.deepseek.com", "sk-xxx", "deepseek-v4-pro");
/// // 推理模型：
/// var client = new OpenAIChatClient("https://api.deepseek.com", "sk-xxx", "deepseek-v4-pro",
///     enableThinking: true, reasoningEffort: "high");
/// </code>
/// </summary>
public sealed class OpenAIChatClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly string _modelName;
    private readonly bool _enableThinking;
    private readonly string? _reasoningEffort;

    private static readonly JsonSerializerOptions _sendJsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    /// <summary>
    /// </summary>
    /// <param name="apiBaseUrl">API 基础地址，如 https://api.deepseek.com 或 https://api.openai.com/v1</param>
    /// <param name="apiKey">API Key</param>
    /// <param name="modelName">模型名，如 deepseek-chat</param>
    /// <param name="timeoutSeconds">请求超时秒数</param>
    /// <param name="enableThinking">是否启用推理模式（DeepSeek thinking）</param>
    /// <param name="reasoningEffort">推理深度：low / medium / high</param>
    public OpenAIChatClient(
        string apiBaseUrl,
        string apiKey,
        string modelName,
        int timeoutSeconds = 120,
        bool enableThinking = false,
        string? reasoningEffort = null)
    {
        _modelName = modelName;
        _enableThinking = enableThinking;
        _reasoningEffort = reasoningEffort;
        var (baseAddress, chatCompletionsPath) = ResolveEndpoint(apiBaseUrl);
        _chatCompletionsPath = chatCompletionsPath;
        _httpClient = new HttpClient
        {
            BaseAddress = baseAddress,
            Timeout = TimeSpan.FromSeconds(timeoutSeconds)
        };
        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", apiKey);
    }

    private readonly string _chatCompletionsPath;

    /// <summary>
    /// 规范化 API 地址，兼容 DeepSeek（/chat/completions）与 OpenAI（/v1/chat/completions）两种写法。
    /// 若用户误填完整 endpoint URL，也会自动剥离重复路径段。
    /// </summary>
    internal static (Uri BaseAddress, string ChatCompletionsPath) ResolveEndpoint(string apiBaseUrl)
    {
        const string completionsSuffix = "/chat/completions";
        var url = apiBaseUrl.Trim().TrimEnd('/');

        if (url.EndsWith(completionsSuffix, StringComparison.OrdinalIgnoreCase))
            url = url[..^completionsSuffix.Length];

        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("API Base URL 不能为空", nameof(apiBaseUrl));

        return (new Uri(url + "/"), "chat/completions");
    }

    /// <summary>
    /// 发送提示词，返回完整文本响应。
    /// </summary>
    /// <param name="prompt">用户提示词</param>
    /// <param name="jsonMode">是否开启 JSON 模式（response_format: json_object）</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>模型响应文本</returns>
    public Task<string> SendAsync(string prompt, bool jsonMode, CancellationToken ct, double? temperature = null, int? maxTokens = null)
        => HttpRetryHelper.WithRetryAsync(
            () => SendOnceAsync(prompt, jsonMode, ct, temperature, maxTokens),
            maxAttempts: 8,
            ct,
            operation: "OpenAI chat completion");

    public Task<string> SendWithImagesAsync(
        string prompt,
        IReadOnlyList<VisionImageInput> images,
        CancellationToken ct,
        double? temperature = null,
        int? maxTokens = null)
    {
        if (images is null || images.Count == 0)
            throw new ArgumentException("至少需要一张图片。", nameof(images));

        return HttpRetryHelper.WithRetryAsync(
            () => SendWithImagesOnceAsync(prompt, images, ct, temperature, maxTokens),
            maxAttempts: 5,
            ct,
            operation: "OpenAI vision completion");
    }

    private async Task<string> SendOnceAsync(
        string prompt, bool jsonMode, CancellationToken ct, double? temperature, int? maxTokens)
    {
        await RemoteApiRateGate.Shared.WaitTurnAsync(ct);
        using var request = BuildRequest(prompt, jsonMode, stream: false, temperature, maxTokens);
        using var response = await _httpClient.SendAsync(request, ct);
        await EnsureSuccessAsync(response, ct);

        var result = await response.Content.ReadFromJsonAsync<ChatCompletionResponse>(_sendJsonOptions, ct);
        return result?.Choices?.FirstOrDefault()?.Message?.Content ?? string.Empty;
    }

    private async Task<string> SendWithImagesOnceAsync(
        string prompt,
        IReadOnlyList<VisionImageInput> images,
        CancellationToken ct,
        double? temperature,
        int? maxTokens)
    {
        await RemoteApiRateGate.Shared.WaitTurnAsync(ct);
        using var request = BuildVisionRequest(prompt, images, temperature, maxTokens);
        using var response = await _httpClient.SendAsync(request, ct);
        await EnsureSuccessAsync(response, ct);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        if (doc.RootElement.TryGetProperty("choices", out var choices)
            && choices.GetArrayLength() > 0
            && choices[0].TryGetProperty("message", out var message)
            && message.TryGetProperty("content", out var content))
        {
            return content.ValueKind == JsonValueKind.String
                ? content.GetString() ?? string.Empty
                : content.ToString();
        }

        return string.Empty;
    }

    /// <summary>
    /// 流式生成 —— 逐块输出文本（SSE 协议）。
    /// 开流前走全局限流；429 时冷却后重试开流（正文生成主路径）。
    /// </summary>
    public async IAsyncEnumerable<string> StreamAsync(
        string prompt,
        [EnumeratorCancellation] CancellationToken ct,
        bool jsonMode = false,
        double? temperature = null,
        int? maxTokens = null)
    {
        using var response = await OpenStreamResponseWithRetryAsync(prompt, jsonMode, ct, temperature, maxTokens);

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        while (!reader.EndOfStream && !ct.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(ct);
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (!line.StartsWith("data: ")) continue;

            var data = line["data: ".Length..];
            if (data == "[DONE]") yield break;

            var content = TryExtractContent(data);
            if (!string.IsNullOrEmpty(content))
                yield return content;
        }
    }

    private Task<HttpResponseMessage> OpenStreamResponseWithRetryAsync(
        string prompt, bool jsonMode, CancellationToken ct, double? temperature, int? maxTokens)
        => HttpRetryHelper.WithRetryAsync(
            () => OpenStreamResponseOnceAsync(prompt, jsonMode, ct, temperature, maxTokens),
            maxAttempts: 8,
            ct,
            operation: "OpenAI chat stream");

    private async Task<HttpResponseMessage> OpenStreamResponseOnceAsync(
        string prompt, bool jsonMode, CancellationToken ct, double? temperature, int? maxTokens)
    {
        await RemoteApiRateGate.Shared.WaitTurnAsync(ct);
        using var request = BuildRequest(prompt, jsonMode, stream: true, temperature, maxTokens);
        var response = await _httpClient.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, ct);
        try
        {
            await EnsureSuccessAsync(response, ct);
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private HttpRequestMessage BuildRequest(
        string prompt, bool jsonMode, bool stream, double? temperature = null, int? maxTokens = null)
    {
        var body = new ChatCompletionRequest
        {
            Model = _modelName,
            Messages = [new() { Role = "user", Content = prompt }],
            Stream = stream,
            Temperature = temperature ?? 0.7,
            MaxTokens = maxTokens
        };

        if (_enableThinking)
        {
            body.Thinking = new() { Type = "enabled" };
            if (!string.IsNullOrWhiteSpace(_reasoningEffort))
                body.ReasoningEffort = _reasoningEffort;
        }

        if (jsonMode)
        {
            body.ResponseFormat = new() { Type = "json_object" };
        }

        var request = new HttpRequestMessage(HttpMethod.Post, _chatCompletionsPath)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(body, _sendJsonOptions),
                Encoding.UTF8,
                "application/json")
        };
        request.Headers.ConnectionClose = true;
        return request;
    }

    private HttpRequestMessage BuildVisionRequest(
        string prompt,
        IReadOnlyList<VisionImageInput> images,
        double? temperature,
        int? maxTokens)
    {
        var contentParts = new List<object>
        {
            new Dictionary<string, object> { ["type"] = "text", ["text"] = prompt }
        };
        foreach (var image in images)
        {
            contentParts.Add(new Dictionary<string, object>
            {
                ["type"] = "image_url",
                ["image_url"] = new Dictionary<string, object>
                {
                    ["url"] = image.ToDataUrl()
                }
            });
        }

        var body = new Dictionary<string, object?>
        {
            ["model"] = _modelName,
            ["messages"] = new object[]
            {
                new Dictionary<string, object>
                {
                    ["role"] = "user",
                    ["content"] = contentParts
                }
            },
            ["stream"] = false,
            ["temperature"] = temperature ?? 0.2
        };
        if (maxTokens is > 0)
            body["max_tokens"] = maxTokens.Value;

        if (_enableThinking)
        {
            body["thinking"] = new Dictionary<string, object> { ["type"] = "enabled" };
            if (!string.IsNullOrWhiteSpace(_reasoningEffort))
                body["reasoning_effort"] = _reasoningEffort;
        }

        var request = new HttpRequestMessage(HttpMethod.Post, _chatCompletionsPath)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(body, _sendJsonOptions),
                Encoding.UTF8,
                "application/json")
        };
        request.Headers.ConnectionClose = true;
        return request;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;

        var body = await response.Content.ReadAsStringAsync(ct);
        var statusCode = (int)response.StatusCode;

        var requestUri = response.RequestMessage?.RequestUri?.ToString() ?? "(unknown)";

        throw statusCode switch
        {
            401 => new InvalidOperationException(
                $"远程 API 认证失败（401）。请检查 API Key 是否正确。响应：{Truncate(body, 300)}"),
            404 => new InvalidOperationException(
                $"远程 API 地址不存在（404）。请确认 API Base URL 填写为 https://ai.hyunapi.top/v1（不要包含 /chat/completions）。实际请求：{requestUri}。响应：{Truncate(body, 300)}"),
            429 => CreateRateLimitException(body),
            >= 500 => new InvalidOperationException(
                $"远程 API 服务器错误（{statusCode}）。请稍后重试。响应：{Truncate(body, 300)}"),
            _ => new InvalidOperationException(
                $"远程 API 请求失败：HTTP {statusCode} {response.ReasonPhrase}。实际请求：{requestUri}。响应：{Truncate(body, 300)}")
        };
    }

    private static RemoteApiRateLimitException CreateRateLimitException(string body)
    {
        RemoteApiRateGate.Shared.NotifyRateLimited(TimeSpan.FromSeconds(65));
        return new RemoteApiRateLimitException(
            $"远程 API 请求频率超限（429）。Free 档约 1 RPM，系统将自动排队等待后重试；也可在 appsettings 将 RemoteApi:MinIntervalSeconds 调大，或升级额度。响应：{Truncate(body, 300)}");
    }

    private static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..maxLength] + "…";

    /// <summary>从 SSE data 行提取 content 字段，解析失败返回 null</summary>
    private static string? TryExtractContent(string data)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            var delta = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("delta");

            return delta.TryGetProperty("content", out var contentProp)
                ? contentProp.GetString()
                : delta.TryGetProperty("reasoning_content", out var reasoningProp)
                    ? reasoningProp.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (KeyNotFoundException)
        {
            return null;
        }
    }

    public void Dispose() => _httpClient.Dispose();
}

// ─── Internal request/response DTOs ──────────────────────────

internal sealed class ChatCompletionRequest
{
    [JsonPropertyName("model")]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyName("messages")]
    public List<ChatMessage> Messages { get; set; } = [];

    [JsonPropertyName("stream")]
    public bool Stream { get; set; }

    [JsonPropertyName("temperature")]
    public double Temperature { get; set; } = 0.7;

    [JsonPropertyName("max_tokens")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MaxTokens { get; set; }

    [JsonPropertyName("response_format")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ResponseFormat? ResponseFormat { get; set; }

    [JsonPropertyName("thinking")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ThinkingConfig? Thinking { get; set; }

    [JsonPropertyName("reasoning_effort")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ReasoningEffort { get; set; }
}

internal sealed class ThinkingConfig
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "enabled";
}

internal sealed class ChatMessage
{
    [JsonPropertyName("role")]
    public string Role { get; set; } = "user";

    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;
}

internal sealed class ResponseFormat
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "json_object";
}

internal sealed class ChatCompletionResponse
{
    [JsonPropertyName("choices")]
    public List<ChatChoice>? Choices { get; set; }

    [JsonPropertyName("usage")]
    public UsageInfo? Usage { get; set; }
}

internal sealed class ChatChoice
{
    [JsonPropertyName("message")]
    public ChatMessage? Message { get; set; }
}

internal sealed class UsageInfo
{
    [JsonPropertyName("prompt_tokens")]
    public int PromptTokens { get; set; }

    [JsonPropertyName("completion_tokens")]
    public int CompletionTokens { get; set; }
}
