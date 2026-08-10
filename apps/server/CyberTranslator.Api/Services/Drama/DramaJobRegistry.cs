using System.Collections.Concurrent;

namespace CyberTranslator.Api.Services.Drama;

public sealed class DramaJobRegistry
{
    private readonly ConcurrentDictionary<Guid, JobEntry> _entries = new();

    public void Register(Guid jobId, CancellationTokenSource cts) =>
        _entries[jobId] = new JobEntry(cts, DateTime.UtcNow);

    public void Unregister(Guid jobId) => _entries.TryRemove(jobId, out _);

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

    private sealed record JobEntry(CancellationTokenSource Cts, DateTime RegisteredAt);
}
