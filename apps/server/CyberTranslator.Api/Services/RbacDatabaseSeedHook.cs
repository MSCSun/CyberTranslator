using CyberTranslator.Core.Persistence;

namespace CyberTranslator.Api.Services;

public sealed class RbacDatabaseSeedHook : IDatabaseSeedHook
{
    private readonly IRbacService _rbac;
    public RbacDatabaseSeedHook(IRbacService rbac) => _rbac = rbac;
    public Task EnsureSeededAsync(CancellationToken ct) => _rbac.EnsureSeededAsync(ct);
}
