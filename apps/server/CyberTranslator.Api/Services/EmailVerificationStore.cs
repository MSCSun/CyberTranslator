using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Api.Services;

public interface IEmailVerificationStore
{
    Task InvalidateActiveAsync(string email, string purpose, CancellationToken ct = default);
    Task CreateAsync(EmailVerificationEntity entity, CancellationToken ct = default);
    Task<EmailVerificationEntity?> FindActiveAsync(string email, string purpose, string code, CancellationToken ct = default);
    Task MarkUsedAsync(Guid id, CancellationToken ct = default);
}

public sealed class SqlSugarEmailVerificationStore : IEmailVerificationStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarEmailVerificationStore(ISqlSugarClient db) => _db = db;

    public Task InvalidateActiveAsync(string email, string purpose, CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return _db.Updateable<EmailVerificationEntity>()
            .SetColumns(x => new EmailVerificationEntity { IsUsed = true })
            .Where(x => x.Email == normalized && x.Purpose == purpose && !x.IsUsed)
            .ExecuteCommandAsync();
    }

    public Task CreateAsync(EmailVerificationEntity entity, CancellationToken ct = default)
        => _db.Insertable(entity).ExecuteCommandAsync();

    public async Task<EmailVerificationEntity?> FindActiveAsync(
        string email, string purpose, string code, CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var now = DateTime.UtcNow;
        var rows = await _db.Queryable<EmailVerificationEntity>()
            .Where(x =>
                x.Email == normalized
                && x.Purpose == purpose
                && x.Code == code
                && !x.IsUsed
                && x.ExpireTime > now)
            .OrderByDescending(x => x.CreatedAt)
            .Take(1)
            .ToListAsync();
        return rows.FirstOrDefault();
    }

    public Task MarkUsedAsync(Guid id, CancellationToken ct = default)
        => _db.Updateable<EmailVerificationEntity>()
            .SetColumns(x => new EmailVerificationEntity { IsUsed = true })
            .Where(x => x.Id == id)
            .ExecuteCommandAsync();
}
