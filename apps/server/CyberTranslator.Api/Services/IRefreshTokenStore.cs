using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Api.Services;

public interface IRefreshTokenStore
{
    Task CreateAsync(RefreshTokenEntity entity, CancellationToken ct = default);
    Task<RefreshTokenEntity?> FindByHashAsync(string tokenHash, CancellationToken ct = default);
    Task<RefreshTokenEntity?> FindAnyByHashAsync(string tokenHash, CancellationToken ct = default);
    Task RevokeAsync(Guid id, string? replacedByHash = null, CancellationToken ct = default);
    Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default);
    Task RevokeBySessionIdAsync(Guid sessionId, CancellationToken ct = default);
}

public sealed class SqlSugarRefreshTokenStore : IRefreshTokenStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarRefreshTokenStore(ISqlSugarClient db)
    {
        _db = db;
    }

    public Task CreateAsync(RefreshTokenEntity entity, CancellationToken ct = default)
        => _db.Insertable(entity).ExecuteCommandAsync();

    public async Task<RefreshTokenEntity?> FindByHashAsync(string tokenHash, CancellationToken ct = default)
        => await _db.Queryable<RefreshTokenEntity>()
            .FirstAsync(x => x.TokenHash == tokenHash && x.RevokedAt == null);

    public async Task<RefreshTokenEntity?> FindAnyByHashAsync(string tokenHash, CancellationToken ct = default)
        => await _db.Queryable<RefreshTokenEntity>()
            .FirstAsync(x => x.TokenHash == tokenHash);

    public async Task RevokeAsync(Guid id, string? replacedByHash = null, CancellationToken ct = default)
    {
        await _db.Updateable<RefreshTokenEntity>()
            .SetColumns(x => new RefreshTokenEntity
            {
                RevokedAt = DateTime.UtcNow,
                ReplacedByTokenHash = replacedByHash
            })
            .Where(x => x.Id == id)
            .ExecuteCommandAsync();
    }

    public async Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default)
    {
        await _db.Updateable<RefreshTokenEntity>()
            .SetColumns(x => new RefreshTokenEntity { RevokedAt = DateTime.UtcNow })
            .Where(x => x.UserId == userId && x.RevokedAt == null)
            .ExecuteCommandAsync();
    }

    public async Task RevokeBySessionIdAsync(Guid sessionId, CancellationToken ct = default)
    {
        _ = ct;
        await _db.Updateable<RefreshTokenEntity>()
            .SetColumns(x => new RefreshTokenEntity { RevokedAt = DateTime.UtcNow })
            .Where(x => x.SessionId == sessionId && x.RevokedAt == null)
            .ExecuteCommandAsync();
    }
}
