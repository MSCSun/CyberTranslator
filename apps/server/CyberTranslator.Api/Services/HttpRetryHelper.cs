using System.Net.Sockets;

namespace CyberTranslator.Api.Services;

/// <summary>远程 API 触发频率限制（HTTP 429），应长间隔重试。</summary>
public sealed class RemoteApiRateLimitException : InvalidOperationException
{
    public RemoteApiRateLimitException(string message) : base(message) { }
}

internal static class HttpRetryHelper
{
    public static bool IsTransient(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (current is RemoteApiRateLimitException)
                return true;

            if (current is HttpRequestException or IOException or SocketException)
                return true;

            if (current is TaskCanceledException && current is not OperationCanceledException)
                return true;

            // OpenAIChatClient 将 5xx 包装为 InvalidOperationException
            if (current is InvalidOperationException ioe
                && (ioe.Message.Contains("（5", StringComparison.Ordinal)
                    || ioe.Message.Contains("服务器错误", StringComparison.Ordinal)
                    || ioe.Message.Contains("频率超限", StringComparison.Ordinal)
                    || ioe.Message.Contains("429", StringComparison.Ordinal)))
                return true;
        }

        return false;
    }

    public static bool IsRateLimit(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (current is RemoteApiRateLimitException) return true;
            if (current is InvalidOperationException ioe
                && (ioe.Message.Contains("频率超限", StringComparison.Ordinal)
                    || ioe.Message.Contains("429", StringComparison.Ordinal)
                    || ioe.Message.Contains("RPM", StringComparison.OrdinalIgnoreCase)))
                return true;
        }

        return false;
    }

    public static async Task<T> WithRetryAsync<T>(
        Func<Task<T>> action,
        int maxAttempts,
        CancellationToken ct,
        ILogger? logger = null,
        string? operation = null)
    {
        if (maxAttempts < 1) maxAttempts = 1;

        Exception? last = null;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                return await action();
            }
            catch (Exception ex) when (attempt < maxAttempts && IsTransient(ex) && !ct.IsCancellationRequested)
            {
                last = ex;
                var delay = IsRateLimit(ex)
                    // Free 档常见 1 RPM：至少等满一分钟再试
                    ? TimeSpan.FromSeconds(65 + (attempt - 1) * 15)
                    : TimeSpan.FromMilliseconds(400 * attempt);

                if (IsRateLimit(ex))
                    RemoteApiRateGate.Shared.NotifyRateLimited(delay);

                logger?.LogWarning(
                    ex,
                    "{Operation} transient failure, retry {Attempt}/{Max} after {DelaySeconds}s",
                    operation ?? "HTTP request",
                    attempt,
                    maxAttempts,
                    delay.TotalSeconds);

                await Task.Delay(delay, ct);
            }
        }

        throw last ?? new InvalidOperationException($"{operation ?? "HTTP request"} failed");
    }
}
