namespace CyberTranslator.Core.Persistence;

public interface IDatabaseSeedHook
{
    Task EnsureSeededAsync(CancellationToken ct);
}
