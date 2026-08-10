using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using Microsoft.Extensions.Options;
using SqlSugar;

namespace CyberTranslator.Api.Services;

public interface ILoginSessionService
{
    Task<Guid> CreateSessionAsync(Guid userId, ClientLoginContext? client, CancellationToken ct = default);
    Task TouchSessionAsync(Guid sessionId, CancellationToken ct = default);
    Task<bool> IsSessionActiveAsync(Guid sessionId, CancellationToken ct = default);
    Task LinkRefreshTokenAsync(Guid sessionId, Guid refreshTokenId, CancellationToken ct = default);
    Task MarkOfflineBySessionIdAsync(Guid sessionId, CancellationToken ct = default);
    Task<PagedLoginSessionsResponse> ListSessionsAsync(
        int page, int pageSize, string? keyword, string? status, CancellationToken ct = default);
    Task RevokeSessionAsync(Guid sessionId, Guid revokedByUserId, CancellationToken ct = default);
    Task RevokeAllSessionsForUserAsync(Guid userId, Guid revokedByUserId, CancellationToken ct = default);
}

public sealed class LoginSessionService : ILoginSessionService
{
    private readonly ISqlSugarClient _db;
    private readonly IRefreshTokenStore _refreshTokens;
    private readonly IIpLocationService _ipLocation;
    private readonly JwtOptions _jwt;
    private readonly ILogger<LoginSessionService> _logger;

    public LoginSessionService(
        ISqlSugarClient db,
        IRefreshTokenStore refreshTokens,
        IIpLocationService ipLocation,
        IOptions<JwtOptions> jwtOptions,
        ILogger<LoginSessionService> logger)
    {
        _db = db;
        _refreshTokens = refreshTokens;
        _ipLocation = ipLocation;
        _jwt = jwtOptions.Value;
        _logger = logger;
    }

    private TimeSpan OnlineIdleTimeout
    {
        get
        {
            var minutes = _jwt.OnlineIdleMinutes ?? _jwt.AccessTokenMinutes + 15;
            return TimeSpan.FromMinutes(Math.Clamp(minutes, 5, 24 * 60));
        }
    }

    public async Task<Guid> CreateSessionAsync(Guid userId, ClientLoginContext? client, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var ip = client?.IpAddress;
        var userAgent = client?.UserAgent;
        var location = await _ipLocation.ResolveAsync(ip, ct);

        var session = new UserLoginSessionEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            IpAddress = ip,
            UserAgent = Truncate(userAgent, 500),
            ClientSource = ClientInfoHelper.ParseClientSource(userAgent),
            LoginLocation = location.LoginLocation,
            Country = location.Country,
            Region = location.Region,
            City = location.City,
            Status = 1,
            LoginAt = now,
            LastActiveAt = now
        };

        await _db.Insertable(session).ExecuteCommandAsync();
        await _db.Updateable<UserEntity>()
            .SetColumns(u => new UserEntity { LastLoginAt = now, UpdatedAt = now })
            .Where(u => u.Id == userId)
            .ExecuteCommandAsync();

        return session.Id;
    }

    public async Task TouchSessionAsync(Guid sessionId, CancellationToken ct = default)
    {
        _ = ct;
        await _db.Updateable<UserLoginSessionEntity>()
            .SetColumns(s => new UserLoginSessionEntity { LastActiveAt = DateTime.UtcNow })
            .Where(s => s.Id == sessionId && s.Status == 1)
            .ExecuteCommandAsync();
    }

    public async Task<bool> IsSessionActiveAsync(Guid sessionId, CancellationToken ct = default)
    {
        _ = ct;
        var session = await _db.Queryable<UserLoginSessionEntity>().FirstAsync(s => s.Id == sessionId);
        if (session is null || session.Status != 1)
        {
            return false;
        }

        return await HasActiveRefreshTokenAsync(sessionId, DateTime.UtcNow);
    }

    public async Task LinkRefreshTokenAsync(Guid sessionId, Guid refreshTokenId, CancellationToken ct = default)
    {
        _ = ct;
        await _db.Updateable<UserLoginSessionEntity>()
            .SetColumns(s => new UserLoginSessionEntity
            {
                RefreshTokenId = refreshTokenId,
                LastActiveAt = DateTime.UtcNow
            })
            .Where(s => s.Id == sessionId)
            .ExecuteCommandAsync();
    }

    public async Task MarkOfflineBySessionIdAsync(Guid sessionId, CancellationToken ct = default)
    {
        _ = ct;
        await _db.Updateable<UserLoginSessionEntity>()
            .SetColumns(s => new UserLoginSessionEntity
            {
                Status = 2,
                LogoutAt = DateTime.UtcNow
            })
            .Where(s => s.Id == sessionId && s.Status == 1)
            .ExecuteCommandAsync();
    }

    public async Task<PagedLoginSessionsResponse> ListSessionsAsync(
        int page, int pageSize, string? keyword, string? status, CancellationToken ct = default)
    {
        _ = ct;
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var now = DateTime.UtcNow;

        var sessions = await _db.Queryable<UserLoginSessionEntity>()
            .OrderBy(s => s.LoginAt, OrderByType.Desc)
            .Take(2000)
            .ToListAsync();

        // 批量查仍有效的 refresh（避免 N+1）
        var openSessionIds = sessions.Where(s => s.Status == 1).Select(s => s.Id).ToList();
        var activeTokenSessionIds = openSessionIds.Count == 0
            ? new HashSet<Guid>()
            : (await _db.Queryable<RefreshTokenEntity>()
                .Where(t => t.SessionId != null
                            && openSessionIds.Contains(t.SessionId.Value)
                            && t.RevokedAt == null
                            && t.ExpiresAt > now)
                .Select(t => t.SessionId!.Value)
                .ToListAsync())
            .ToHashSet();

        // refresh 已失效但仍 Status=1：落库为已退出，避免长期假「在线」
        var deadWithoutToken = sessions
            .Where(s => s.Status == 1 && !activeTokenSessionIds.Contains(s.Id))
            .Select(s => s.Id)
            .ToList();
        if (deadWithoutToken.Count > 0)
        {
            await _db.Updateable<UserLoginSessionEntity>()
                .SetColumns(s => new UserLoginSessionEntity
                {
                    Status = 2,
                    LogoutAt = now
                })
                .Where(s => deadWithoutToken.Contains(s.Id) && s.Status == 1)
                .ExecuteCommandAsync();

            foreach (var session in sessions.Where(s => deadWithoutToken.Contains(s.Id)))
            {
                session.Status = 2;
                session.LogoutAt ??= now;
            }

            _logger.LogInformation(
                "Reconciled {Count} login sessions with expired refresh tokens to offline",
                deadWithoutToken.Count);
        }

        var userIds = sessions.Select(s => s.UserId).Distinct().ToList();
        var users = userIds.Count == 0
            ? []
            : await _db.Queryable<UserEntity>().Where(u => userIds.Contains(u.Id)).ToListAsync();
        var userMap = users.ToDictionary(u => u.Id);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim();
            sessions = sessions.Where(s =>
            {
                userMap.TryGetValue(s.UserId, out var user);
                return (user?.Email.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (user?.NickName?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (s.IpAddress?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (s.ClientSource?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (s.LoginLocation?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false);
            }).ToList();
        }

        var idle = OnlineIdleTimeout;
        var items = new List<LoginSessionItem>(sessions.Count);
        foreach (var session in sessions)
        {
            userMap.TryGetValue(session.UserId, out var user);
            var hasToken = activeTokenSessionIds.Contains(session.Id);
            var isOnline = IsSessionOnline(session, hasToken, now, idle);
            items.Add(new LoginSessionItem(
                session.Id,
                session.UserId,
                user?.Email ?? string.Empty,
                user?.NickName ?? user?.Email ?? string.Empty,
                session.IpAddress,
                session.ClientSource,
                session.UserAgent,
                session.LoginLocation,
                session.Country,
                session.Region,
                session.City,
                ResolveStatusLabel(session, isOnline),
                isOnline,
                session.LoginAt,
                session.LastActiveAt,
                session.LogoutAt));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            items = status.Trim().ToLowerInvariant() switch
            {
                "online" => items.Where(x => x.IsOnline).ToList(),
                "offline" => items.Where(x => !x.IsOnline && x.Status != "已强制下线").ToList(),
                "revoked" => items.Where(x => x.Status == "已强制下线").ToList(),
                _ => items
            };
        }

        var total = items.Count;
        var onlineCount = items.Count(x => x.IsOnline);
        var pageItems = items.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new PagedLoginSessionsResponse(pageItems, page, pageSize, total, onlineCount);
    }

    public async Task RevokeSessionAsync(Guid sessionId, Guid revokedByUserId, CancellationToken ct = default)
    {
        _ = ct;
        await _refreshTokens.RevokeBySessionIdAsync(sessionId);
        await _db.Updateable<UserLoginSessionEntity>()
            .SetColumns(s => new UserLoginSessionEntity
            {
                Status = 3,
                LogoutAt = DateTime.UtcNow,
                RevokedByUserId = revokedByUserId
            })
            .Where(s => s.Id == sessionId)
            .ExecuteCommandAsync();
    }

    public async Task RevokeAllSessionsForUserAsync(Guid userId, Guid revokedByUserId, CancellationToken ct = default)
    {
        _ = ct;
        var sessionIds = await _db.Queryable<UserLoginSessionEntity>()
            .Where(s => s.UserId == userId && s.Status == 1)
            .Select(s => s.Id)
            .ToListAsync();

        foreach (var sessionId in sessionIds)
        {
            await RevokeSessionAsync(sessionId, revokedByUserId, ct);
        }
    }

    private Task<bool> HasActiveRefreshTokenAsync(Guid sessionId, DateTime now)
        => _db.Queryable<RefreshTokenEntity>()
            .AnyAsync(t => t.SessionId == sessionId && t.RevokedAt == null && t.ExpiresAt > now);

    /// <summary>
    /// 在线 = 会话未退出/未强制下线 + refresh 仍有效 + 最近有 API 活跃（LastActiveAt）。
    /// 关浏览器不点退出时，refresh 可能仍有效数天，不能单靠 refresh 判定在线。
    /// </summary>
    private static bool IsSessionOnline(
        UserLoginSessionEntity session,
        bool hasActiveRefreshToken,
        DateTime now,
        TimeSpan idleTimeout)
    {
        if (session.Status != 1 || !hasActiveRefreshToken)
        {
            return false;
        }

        var lastActive = session.LastActiveAt ?? session.LoginAt;
        return now - lastActive <= idleTimeout;
    }

    private static string ResolveStatusLabel(UserLoginSessionEntity session, bool isOnline)
    {
        if (isOnline)
        {
            return "在线";
        }

        return session.Status switch
        {
            3 => "已强制下线",
            2 => "已退出",
            _ => "已离线"
        };
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length <= maxLength)
        {
            return value;
        }

        return value[..maxLength];
    }
}
