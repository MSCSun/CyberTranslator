using System.Security.Cryptography;
using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, ClientLoginContext? client = null, CancellationToken ct = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, ClientLoginContext? client = null, CancellationToken ct = default);
    Task<AuthResponse> GuestLoginAsync(ClientLoginContext? client = null, CancellationToken ct = default);
    Task<AuthResponse> RefreshTokenAsync(string refreshToken, CancellationToken ct = default);
    Task LogoutAsync(string? refreshToken, CancellationToken ct = default);
    Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default);
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);
}

public sealed class AuthService : IAuthService
{
    public const string PasswordResetPurpose = "password-reset";
    private static readonly TimeSpan CodeTtl = TimeSpan.FromMinutes(15);

    private readonly IUserStore _users;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IRbacService _rbac;
    private readonly IGuestAccessService _guestAccess;
    private readonly IEmailVerificationStore _verifications;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IUserStore users,
        IJwtTokenService jwtTokenService,
        IRbacService rbac,
        IGuestAccessService guestAccess,
        IEmailVerificationStore verifications,
        IEmailSender emailSender,
        ILogger<AuthService> logger)
    {
        _users = users;
        _jwtTokenService = jwtTokenService;
        _rbac = rbac;
        _guestAccess = guestAccess;
        _verifications = verifications;
        _emailSender = emailSender;
        _logger = logger;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, ClientLoginContext? client = null, CancellationToken ct = default)
    {
        if (!PasswordRules.IsStrong(request.Password))
        {
            throw new InvalidOperationException(PasswordRules.RequirementMessage);
        }

        var exists = await _users.FindByEmailAsync(request.Email);
        if (exists is not null)
        {
            throw new InvalidOperationException("邮箱已注册。");
        }

        var hash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        var user = await _users.CreateAsync(request.Email, hash, request.NickName?.Trim() ?? "Neon User");
        await _rbac.AssignDefaultRoleAsync(user.Id, ct);
        return await _jwtTokenService.CreateTokenAsync(user, client, ct);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, ClientLoginContext? client = null, CancellationToken ct = default)
    {
        var user = await _users.FindByEmailAsync(request.Email);
        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            throw new InvalidOperationException("邮箱或密码错误。");
        }

        if (user.IsGuest)
        {
            throw new InvalidOperationException("游客账号不能使用密码登录，请使用游客登录入口。");
        }

        if (user.Status != 1)
        {
            throw new InvalidOperationException("账户已被停用，请联系管理员。");
        }

        return await _jwtTokenService.CreateTokenAsync(user, client, ct);
    }

    public async Task<AuthResponse> GuestLoginAsync(ClientLoginContext? client = null, CancellationToken ct = default)
    {
        if (!await _guestAccess.IsEnabledAsync(ct))
        {
            throw new InvalidOperationException("游客登录未开放。");
        }

        await _guestAccess.CleanupExpiredGuestsAsync(ct);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"guest-{Guid.NewGuid():N}@guest.local";
        var nickName = $"游客{suffix}";
        var passwordBytes = RandomNumberGenerator.GetBytes(32);
        var password = Convert.ToBase64String(passwordBytes);
        var hash = BCrypt.Net.BCrypt.HashPassword(password);
        var expiresAt = DateTime.UtcNow.Add(GuestAccessService.GuestTtl);

        var user = await _users.CreateGuestAsync(email, hash, nickName, expiresAt);
        await _rbac.AssignGuestRoleAsync(user.Id, ct);
        _logger.LogInformation("Created guest user {UserId} expires {ExpiresAt}", user.Id, expiresAt);
        return await _jwtTokenService.CreateTokenAsync(user, client, ct);
    }

    public Task<AuthResponse> RefreshTokenAsync(string refreshToken, CancellationToken ct = default)
        => _jwtTokenService.RefreshAsync(refreshToken, ct);

    public Task LogoutAsync(string? refreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return Task.CompletedTask;
        }

        return _jwtTokenService.RevokeRefreshTokenAsync(refreshToken, ct);
    }

    public async Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default)
    {
        var email = request.Email?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
        {
            throw new InvalidOperationException("请输入有效的邮箱地址。");
        }

        const string genericMessage = "若该邮箱已注册，验证码将发送至邮箱（15 分钟内有效）。";
        var user = await _users.FindByEmailAsync(email);
        if (user is null || user.Status != 1 || user.IsGuest)
        {
            // 避免邮箱枚举；游客不可重置密码
            return new ForgotPasswordResponse(genericMessage, "none");
        }

        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        var normalized = email.Trim().ToLowerInvariant();
        await _verifications.InvalidateActiveAsync(normalized, PasswordResetPurpose, ct);
        await _verifications.CreateAsync(new EmailVerificationEntity
        {
            Id = Guid.NewGuid(),
            Email = normalized,
            Code = code,
            Purpose = PasswordResetPurpose,
            ExpireTime = DateTime.UtcNow.Add(CodeTtl),
            IsUsed = false,
            CreatedAt = DateTime.UtcNow
        }, ct);

        try
        {
            await _emailSender.SendAsync(
                normalized,
                "PeaceTalk 密码重置验证码",
                $"您的密码重置验证码为：{code}，{CodeTtl.TotalMinutes} 分钟内有效。",
                ct);
            return new ForgotPasswordResponse(genericMessage, "email");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send password reset email to {Email}", normalized);
            return new ForgotPasswordResponse(genericMessage, "dev", code);
        }
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        if (!PasswordRules.IsStrong(request.NewPassword))
        {
            throw new InvalidOperationException(PasswordRules.RequirementMessage);
        }

        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _users.FindByEmailAsync(email);
        if (user is null || user.IsGuest)
        {
            throw new InvalidOperationException("验证码无效或已过期。");
        }

        var record = await _verifications.FindActiveAsync(email, PasswordResetPurpose, request.Code.Trim(), ct);
        if (record is null || record.ExpireTime < DateTime.UtcNow)
        {
            throw new InvalidOperationException("验证码无效或已过期。");
        }

        await _verifications.MarkUsedAsync(record.Id, ct);
        var hash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        await _users.UpdatePasswordHashAsync(user.Id, hash, ct);
    }
}
