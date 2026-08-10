using System.Collections.Concurrent;

namespace CyberTranslator.Api.Services;

/// <summary>
/// 全局任务取消注册表。Hub 在执行长时间任务时注册 CancellationTokenSource，
/// 用户调用暂停/取消时通过此注册表触发中断。
/// </summary>
public sealed class NovelJobRegistry
{
    private readonly ConcurrentDictionary<Guid, JobEntry> _entries = new();

    public void Register(Guid jobId, CancellationTokenSource cts)
    {
        _entries[jobId] = new JobEntry(cts, DateTime.UtcNow);
    }

    public void Unregister(Guid jobId)
    {
        _entries.TryRemove(jobId, out _);
    }

    public bool TryCancel(Guid jobId)
    {
        if (!_entries.TryGetValue(jobId, out var entry)) return false;
        try
        {
            entry.Cts.Cancel();
            return true;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
    }

    public bool IsRegistered(Guid jobId) => _entries.ContainsKey(jobId);

    private sealed record JobEntry(CancellationTokenSource Cts, DateTime RegisteredAt);
}
