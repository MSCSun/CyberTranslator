using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CyberTranslator.Api.Services;

/// <summary>
/// 包装任意 ILLMClient，在 Send/Stream 完成后异步写入 ModelRequestLog。
/// </summary>
public sealed class LoggingLLMClient : ILLMClient
{
    private readonly ILLMClient _inner;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger _logger;
    private readonly Guid _userId;
    private readonly Guid _providerId;
    private readonly string _purpose;
    private readonly string _defaultModel;

    public LoggingLLMClient(
        ILLMClient inner,
        IServiceScopeFactory scopeFactory,
        ILogger logger,
        Guid userId,
        Guid providerId,
        string purpose,
        string defaultModel)
    {
        _inner = inner;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _userId = userId;
        _providerId = providerId;
        _purpose = purpose;
        _defaultModel = defaultModel;
    }

    public async Task<string> SendAsync(
        string prompt,
        bool jsonMode,
        CancellationToken ct,
        string? model = null,
        double? temperature = null,
        int? maxTokens = null)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await _inner.SendAsync(prompt, jsonMode, ct, model, temperature, maxTokens);
            sw.Stop();
            QueueLog("Send", prompt, result, model, true, null, sw.ElapsedMilliseconds);
            return result;
        }
        catch (Exception ex)
        {
            sw.Stop();
            QueueLog("Send", prompt, null, model, false, ex.Message, sw.ElapsedMilliseconds);
            throw;
        }
    }

    public async IAsyncEnumerable<string> StreamAsync(
        string prompt,
        [EnumeratorCancellation] CancellationToken ct,
        string? model = null,
        bool jsonMode = false,
        double? temperature = null,
        int? maxTokens = null)
    {
        var sw = Stopwatch.StartNew();
        var sb = new StringBuilder();
        Exception? caught = null;
        await using var enumerator = _inner.StreamAsync(prompt, ct, model, jsonMode, temperature, maxTokens).GetAsyncEnumerator(ct);

        while (true)
        {
            var moved = false;
            try
            {
                moved = await enumerator.MoveNextAsync();
            }
            catch (Exception ex)
            {
                caught = ex;
            }

            if (caught is not null)
            {
                sw.Stop();
                QueueLog("Stream", prompt, sb.Length > 0 ? sb.ToString() : null, model, false, caught.Message, sw.ElapsedMilliseconds);
                throw caught;
            }

            if (!moved) break;

            sb.Append(enumerator.Current);
            yield return enumerator.Current;
        }

        sw.Stop();
        QueueLog("Stream", prompt, sb.ToString(), model, true, null, sw.ElapsedMilliseconds);
    }

    public async Task<string> SendWithImagesAsync(
        string prompt,
        IReadOnlyList<VisionImageInput> images,
        CancellationToken ct,
        string? model = null,
        double? temperature = null,
        int? maxTokens = null)
    {
        var sw = Stopwatch.StartNew();
        var preview = $"[vision x{images.Count}] {prompt}";
        try
        {
            var result = await _inner.SendWithImagesAsync(prompt, images, ct, model, temperature, maxTokens);
            sw.Stop();
            QueueLog("Vision", preview, result, model, true, null, sw.ElapsedMilliseconds);
            return result;
        }
        catch (Exception ex)
        {
            sw.Stop();
            QueueLog("Vision", preview, null, model, false, ex.Message, sw.ElapsedMilliseconds);
            throw;
        }
    }

    private void QueueLog(
        string callType,
        string prompt,
        string? response,
        string? model,
        bool success,
        string? errorMessage,
        long durationMs)
    {
        var log = new ModelRequestLogEntity
        {
            UserId = _userId,
            ProviderId = _providerId,
            Purpose = _purpose,
            ModelName = string.IsNullOrWhiteSpace(model) ? _defaultModel : model,
            CallType = callType,
            PromptPreview = Truncate(prompt, 800),
            ResponsePreview = Truncate(response, 800),
            TokensIn = EstimateTokens(prompt),
            TokensOut = EstimateTokens(response),
            Success = success,
            ErrorMessage = Truncate(errorMessage, 2000),
            DurationMs = (int)Math.Min(durationMs, int.MaxValue),
            CreatedAt = DateTime.UtcNow
        };

        _ = Task.Run(async () =>
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<IModelProviderStore>();
                await store.CreateLogAsync(log, CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to persist ModelRequestLog for user {UserId}", _userId);
            }
        });
    }

    /// <summary>粗估 token：中文为主时约 2 字/token。</summary>
    internal static int EstimateTokens(string? text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        return Math.Max(1, (int)Math.Ceiling(text.Length / 2.0));
    }

    private static string? Truncate(string? text, int max)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return text.Length <= max ? text : text[..max];
    }
}
