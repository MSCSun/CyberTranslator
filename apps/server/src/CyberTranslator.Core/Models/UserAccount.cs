namespace CyberTranslator.Core.Models;

public sealed record UserAccount(
    Guid Id,
    string Email,
    string PasswordHash,
    string NickName,
    string Role,
    bool EmailVerified,
    DateTimeOffset CreatedAt,
    int Status = 1,
    bool IsGuest = false,
    DateTimeOffset? GuestExpiresAt = null);
