namespace CyberTranslator.Core.Models;

public sealed record UserListItem(
    Guid Id,
    string Email,
    string NickName,
    string Role,
    int Status,
    bool EmailVerified,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string>? Roles = null,
    bool IsGuest = false);
