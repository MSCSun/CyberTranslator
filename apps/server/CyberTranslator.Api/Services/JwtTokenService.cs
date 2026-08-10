using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CyberTranslator.Api.Services;

public interface IJwtTokenService
{
    Task<AuthResponse> CreateTokenAsync(UserAccount user, ClientLoginContext? client = null, CancellationToken ct = default);
    Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken ct = default);
    Task RevokeRefreshTokenAsync(string refreshToken, CancellationToken ct = default);
}

public sealed class JwtTokenService : IJwtTokenService
{
    private readonly JwtOptions _options;
    private readonly IRefreshTokenStore _refreshTokens;
    private readonly IUserStore _users;
    private readonly IRbacService _rbac;
    private readonly ILoginSessionService _loginSessions;

    public JwtTokenService(
        IOptions<JwtOptions> options,
        IRefreshTokenStore refreshTokens,
        IUserStore users,
        IRbacService rbac,
        ILoginSessionService loginSessions)
    {
        _options = options.Value;
        _refreshTokens = refreshTokens;
        _users = users;
        _rbac = rbac;
        _loginSessions = loginSessions;
    }

    public Task<AuthResponse> CreateTokenAsync(UserAccount user, ClientLoginContext? client = null, CancellationToken ct = default)
        => IssueTokenPairAsync(user, client, null, ct);

    public async Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new InvalidOperationException("缺少刷新令牌。");
        }

        var hash = HashToken(refreshToken);
        var stored = await _refreshTokens.FindByHashAsync(hash, ct);
        if (stored is null || stored.ExpiresAt <= DateTime.UtcNow)
        {
            throw new InvalidOperationException("刷新令牌无效或已过期，请重新登录。");
        }

        if (stored.SessionId.HasValue
            && !await _loginSessions.IsSessionActiveAsync(stored.SessionId.Value, ct))
        {
            throw new InvalidOperationException("登录会话已失效，请重新登录。");
        }

        var user = await _users.FindByIdAsync(stored.UserId);
        if (user is null)
        {
            throw new InvalidOperationException("用户不存在。");
        }

        if (user.Status != 1)
        {
            throw new InvalidOperationException("账户已被停用，请联系管理员。");
        }

        if (user.IsGuest
            && user.GuestExpiresAt is { } expires
            && expires <= DateTimeOffset.UtcNow)
        {
            throw new InvalidOperationException("游客会话已过期，请重新进入游客登录。");
        }

        var response = await IssueTokenPairAsync(user, null, stored.SessionId, ct);
        await _refreshTokens.RevokeAsync(stored.Id, HashToken(response.RefreshToken), ct);
        return response;
    }

    public async Task RevokeRefreshTokenAsync(string refreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var hash = HashToken(refreshToken);
        var stored = await _refreshTokens.FindByHashAsync(hash, ct);
        if (stored is not null)
        {
            await _refreshTokens.RevokeAsync(stored.Id, ct: ct);
            if (stored.SessionId.HasValue)
            {
                await _loginSessions.MarkOfflineBySessionIdAsync(stored.SessionId.Value, ct);
            }
        }
    }

    private async Task<AuthResponse> IssueTokenPairAsync(
        UserAccount user,
        ClientLoginContext? client,
        Guid? existingSessionId,
        CancellationToken ct)
    {
        Guid sessionId;
        if (existingSessionId.HasValue)
        {
            sessionId = existingSessionId.Value;
            await _loginSessions.TouchSessionAsync(sessionId, ct);
        }
        else
        {
            sessionId = await _loginSessions.CreateSessionAsync(user.Id, client, ct);
        }

        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(_options.AccessTokenMinutes);
        var access = await _rbac.GetUserAccessAsync(user.Id, ct);
        var primaryRole = access.Roles.FirstOrDefault() ?? user.Role;

        var claimList = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new("nickName", user.NickName),
            new("sid", sessionId.ToString())
        };

        foreach (var role in access.Roles)
        {
            claimList.Add(new Claim(ClaimTypes.Role, role));
        }

        if (access.Roles.Count == 0)
        {
            claimList.Add(new Claim(ClaimTypes.Role, user.Role));
        }

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claimList,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        var accessToken = new JwtSecurityTokenHandler().WriteToken(token);
        var refreshToken = GenerateRefreshToken();
        var refreshExpiresAt = DateTime.UtcNow.AddDays(_options.RefreshTokenDays);
        var refreshEntityId = Guid.NewGuid();

        await _refreshTokens.CreateAsync(new RefreshTokenEntity
        {
            Id = refreshEntityId,
            UserId = user.Id,
            TokenHash = HashToken(refreshToken),
            ExpiresAt = refreshExpiresAt,
            CreatedAt = DateTime.UtcNow,
            SessionId = sessionId
        }, ct);

        await _loginSessions.LinkRefreshTokenAsync(sessionId, refreshEntityId, ct);

        var profile = new UserProfile(
            user.Id,
            user.Email,
            user.NickName,
            primaryRole,
            user.EmailVerified,
            access.Roles.ToList(),
            access.Permissions.ToList(),
            user.IsGuest);
        return new AuthResponse(accessToken, refreshToken, expiresAt, profile);
    }

    private static string GenerateRefreshToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string HashToken(string token)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(hash);
    }
}
