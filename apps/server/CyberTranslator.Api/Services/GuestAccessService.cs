using CyberTranslator.Api.Models;
using SqlSugar;

namespace CyberTranslator.Api.Services;

public interface IGuestAccessService
{
    Task<GuestAccessDto> GetAsync(CancellationToken ct = default);
    Task<GuestAccessDto> UpdateAsync(UpdateGuestAccessRequest request, CancellationToken ct = default);
    Task<bool> IsEnabledAsync(CancellationToken ct = default);
    Task CleanupExpiredGuestsAsync(CancellationToken ct = default);
}

public sealed class GuestAccessService : IGuestAccessService
{
    public const string SettingsId = "default";
    public static readonly TimeSpan GuestTtl = TimeSpan.FromDays(7);

    private readonly ISqlSugarClient _db;
    private readonly IRefreshTokenStore _refreshTokens;
    private readonly ILoginSessionService _loginSessions;
    private readonly ILogger<GuestAccessService> _logger;

    public GuestAccessService(
        ISqlSugarClient db,
        IRefreshTokenStore refreshTokens,
        ILoginSessionService loginSessions,
        ILogger<GuestAccessService> logger)
    {
        _db = db;
        _refreshTokens = refreshTokens;
        _loginSessions = loginSessions;
        _logger = logger;
    }

    public async Task<GuestAccessDto> GetAsync(CancellationToken ct = default)
    {
        var row = await EnsureRowAsync(ct);
        return new GuestAccessDto(row.Enabled);
    }

    public async Task<GuestAccessDto> UpdateAsync(UpdateGuestAccessRequest request, CancellationToken ct = default)
    {
        var row = await EnsureRowAsync(ct);
        row.Enabled = request.Enabled;
        row.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(row).ExecuteCommandAsync();
        return new GuestAccessDto(row.Enabled);
    }

    public async Task<bool> IsEnabledAsync(CancellationToken ct = default)
    {
        var row = await EnsureRowAsync(ct);
        return row.Enabled;
    }

    public async Task CleanupExpiredGuestsAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var expiredIds = await _db.Queryable<UserEntity>()
            .Where(u => u.IsGuest && u.Status == 1 && u.GuestExpiresAt != null && u.GuestExpiresAt < now)
            .Select(u => u.Id)
            .ToListAsync();

        if (expiredIds.Count == 0) return;

        await _db.Updateable<UserEntity>()
            .SetColumns(u => new UserEntity { Status = 0, UpdatedAt = now })
            .Where(u => expiredIds.Contains(u.Id))
            .ExecuteCommandAsync();

        foreach (var userId in expiredIds)
        {
            try
            {
                await _refreshTokens.RevokeAllForUserAsync(userId, ct);
                await _loginSessions.RevokeAllSessionsForUserAsync(userId, userId, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to revoke sessions for expired guest {UserId}", userId);
            }
        }

        _logger.LogInformation("Deactivated {Count} expired guest accounts", expiredIds.Count);
    }

    private async Task<GuestAccessSettingsEntity> EnsureRowAsync(CancellationToken ct)
    {
        var row = await _db.Queryable<GuestAccessSettingsEntity>().InSingleAsync(SettingsId);
        if (row is not null) return row;

        row = new GuestAccessSettingsEntity
        {
            Id = SettingsId,
            Enabled = true,
            UpdatedAt = DateTime.UtcNow
        };
        try
        {
            await _db.Insertable(row).ExecuteCommandAsync();
        }
        catch
        {
            row = await _db.Queryable<GuestAccessSettingsEntity>().InSingleAsync(SettingsId)
                  ?? row;
        }

        return row;
    }
}
