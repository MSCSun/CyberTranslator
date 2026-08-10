using CyberTranslator.Core.Models;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface IUserStore
{
    Task<UserAccount?> FindByEmailAsync(string email);
    Task<UserAccount?> FindByIdAsync(Guid id);
    Task<UserAccount> CreateAsync(string email, string passwordHash, string nickName);
    Task<UserAccount> CreateGuestAsync(string email, string passwordHash, string nickName, DateTime expiresAtUtc);
    Task<UserPreference> GetPreferenceAsync(Guid userId);
    Task<PagedUsersResponse> ListAsync(int page, int pageSize, string? keyword, CancellationToken ct = default);
    Task<bool> UpdateProfileAsync(Guid userId, string nickName, string email, CancellationToken ct = default);
    Task<bool> UpdateUserAsync(Guid userId, string nickName, string email, string role, int status, CancellationToken ct = default);
    Task<bool> UpdatePasswordHashAsync(Guid userId, string passwordHash, CancellationToken ct = default);
    Task<bool> IsEmailTakenAsync(string email, Guid? excludeUserId = null, CancellationToken ct = default);
}
