namespace CyberTranslator.Api.Services;

/// <summary>
/// 远程 Chat 请求全局限流闸门。
/// HyunAPI Free 档常见 1 RPM：任意两次 chat/completions 之间至少间隔 MinInterval。
/// </summary>
public sealed class RemoteApiRateGate
{
    public static RemoteApiRateGate Shared { get; } = new();

    private readonly object _lock = new();
    private DateTime _nextAllowedUtc = DateTime.MinValue;
    private TimeSpan _minInterval = TimeSpan.FromSeconds(62);

    /// <summary>两次远程 Chat 请求的最小间隔。设为 0 关闭主动限流。</summary>
    public TimeSpan MinInterval
    {
        get { lock (_lock) return _minInterval; }
        set
        {
            lock (_lock)
            {
                _minInterval = value < TimeSpan.Zero ? TimeSpan.Zero : value;
            }
        }
    }

    public void Configure(int minIntervalSeconds)
    {
        MinInterval = TimeSpan.FromSeconds(Math.Max(0, minIntervalSeconds));
    }

    /// <summary>拿到下一次发请求的名额；必要时等待。</summary>
    public async Task WaitTurnAsync(CancellationToken ct)
    {
        TimeSpan delay;
        lock (_lock)
        {
            var now = DateTime.UtcNow;
            delay = _nextAllowedUtc > now ? _nextAllowedUtc - now : TimeSpan.Zero;
            var start = now + delay;
            var interval = _minInterval;
            _nextAllowedUtc = interval <= TimeSpan.Zero
                ? start
                : start + interval;
        }

        if (delay > TimeSpan.Zero)
            await Task.Delay(delay, ct);
    }

    /// <summary>收到 429 后强制冷却（至少再等满一分钟）。</summary>
    public void NotifyRateLimited(TimeSpan? cooldown = null)
    {
        var wait = cooldown ?? TimeSpan.FromSeconds(65);
        lock (_lock)
        {
            var until = DateTime.UtcNow + wait;
            if (until > _nextAllowedUtc)
                _nextAllowedUtc = until;
        }
    }
}
