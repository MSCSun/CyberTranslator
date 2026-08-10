using CyberTranslator.Core.Models;

namespace CyberTranslator.Api.Models;

public sealed record RegisterRequest(string Email, string Password, string? NickName);
public sealed record LoginRequest(string Email, string Password);
public sealed record AuthResponse(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt, UserProfile User);
public sealed record UserProfile(
    Guid Id,
    string Email,
    string NickName,
    string Role,
    bool EmailVerified,
    IReadOnlyList<string>? Roles = null,
    IReadOnlyList<string>? Permissions = null,
    bool IsGuest = false);

public sealed record GuestAccessDto(bool Enabled);

public sealed record UpdateGuestAccessRequest(bool Enabled);
public sealed record RefreshTokenRequest(string RefreshToken);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ForgotPasswordResponse(
    string Message,
    string Delivery,
    string? DevCode = null);

public sealed record ResetPasswordRequest(string Email, string Code, string NewPassword);

public sealed record UpdateProfileRequest(string? NickName, string? Email);

public sealed record AdminUpdateUserRequest(string? NickName, string? Email, string? Role, int? Status);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record AdminResetPasswordRequest(string NewPassword);

public sealed record ClientLoginContext(string? IpAddress, string? UserAgent);

public sealed record LoginSessionItem(
    Guid Id,
    Guid UserId,
    string Email,
    string NickName,
    string? IpAddress,
    string? ClientSource,
    string? UserAgent,
    string? LoginLocation,
    string? Country,
    string? Region,
    string? City,
    string Status,
    bool IsOnline,
    DateTime LoginAt,
    DateTime? LastActiveAt,
    DateTime? LogoutAt);

public sealed record PagedLoginSessionsResponse(
    IReadOnlyList<LoginSessionItem> Items,
    int Page,
    int PageSize,
    int Total,
    int OnlineCount);
