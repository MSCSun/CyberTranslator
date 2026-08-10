using System.Collections.Concurrent;
using CyberTranslator.Core.Models;
using CyberTranslator.Infrastructure.Abstractions;

namespace CyberTranslator.Api.Services;

public sealed class InMemoryUserStore : IUserStore
{
    private readonly ConcurrentDictionary<Guid, UserAccount> _users = new();
    private readonly ConcurrentDictionary<Guid, UserPreference> _preferences = new();

    public Task<UserAccount?> FindByEmailAsync(string email)
    {
        var user = _users.Values.FirstOrDefault(x => x.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(user);
    }

    public Task<UserAccount?> FindByIdAsync(Guid id)
    {
        _users.TryGetValue(id, out var user);
        return Task.FromResult(user);
    }

    public Task<UserAccount> CreateAsync(string email, string passwordHash, string nickName)
    {
        var user = new UserAccount(Guid.NewGuid(), email.Trim().ToLowerInvariant(), passwordHash, nickName, "User", true, DateTimeOffset.UtcNow);
        _users[user.Id] = user;
        _preferences[user.Id] = new UserPreference(user.Id, "en", "zh", 1.0, "default", "qwen2:7b", true, true);
        return Task.FromResult(user);
    }

    public Task<UserAccount> CreateGuestAsync(string email, string passwordHash, string nickName, DateTime expiresAtUtc)
    {
        _ = expiresAtUtc;
        var user = new UserAccount(
            Guid.NewGuid(),
            email.Trim().ToLowerInvariant(),
            passwordHash,
            nickName,
            RbacPermissions.RoleGuest,
            true,
            DateTimeOffset.UtcNow,
            1,
            true);
        _users[user.Id] = user;
        _preferences[user.Id] = new UserPreference(user.Id, "en", "zh", 1.0, "default", "qwen2:7b", true, true);
        return Task.FromResult(user);
    }

    public Task<UserPreference> GetPreferenceAsync(Guid userId)
    {
        var preference = _preferences.GetOrAdd(userId, id => new UserPreference(id, "en", "zh", 1.0, "default", "qwen2:7b", true, true));
        return Task.FromResult(preference);
    }

    public Task<PagedUsersResponse> ListAsync(int page, int pageSize, string? keyword, CancellationToken ct = default)
    {
        var query = _users.Values.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            query = query.Where(u =>
                u.Email.Contains(k, StringComparison.OrdinalIgnoreCase)
                || u.NickName.Contains(k, StringComparison.OrdinalIgnoreCase));
        }

        var items = query
            .OrderByDescending(u => u.CreatedAt)
            .ToList();
        var total = items.Count;
        var paged = items
            .Skip((Math.Max(page, 1) - 1) * Math.Clamp(pageSize, 1, 100))
            .Take(Math.Clamp(pageSize, 1, 100))
            .Select(ToListItem)
            .ToList();
        return Task.FromResult(new PagedUsersResponse(paged, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), total));
    }

    public Task<bool> UpdateProfileAsync(Guid userId, string nickName, string email, CancellationToken ct = default)
    {
        if (!_users.TryGetValue(userId, out var user)) return Task.FromResult(false);
        _users[userId] = user with { NickName = nickName, Email = email.Trim().ToLowerInvariant() };
        return Task.FromResult(true);
    }

    public Task<bool> UpdateUserAsync(Guid userId, string nickName, string email, string role, int status, CancellationToken ct = default)
    {
        if (!_users.TryGetValue(userId, out var user)) return Task.FromResult(false);
        _users[userId] = user with
        {
            NickName = nickName,
            Email = email.Trim().ToLowerInvariant(),
            Role = role,
        };
        return Task.FromResult(true);
    }

    public Task<bool> UpdatePasswordHashAsync(Guid userId, string passwordHash, CancellationToken ct = default)
    {
        if (!_users.TryGetValue(userId, out var user)) return Task.FromResult(false);
        _users[userId] = user with { PasswordHash = passwordHash };
        return Task.FromResult(true);
    }

    public Task<bool> IsEmailTakenAsync(string email, Guid? excludeUserId = null, CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var taken = _users.Values.Any(u =>
            u.Email.Equals(normalized, StringComparison.OrdinalIgnoreCase)
            && (!excludeUserId.HasValue || u.Id != excludeUserId.Value));
        return Task.FromResult(taken);
    }

    private static UserListItem ToListItem(UserAccount user) =>
        new(user.Id, user.Email, user.NickName, user.Role, user.Status, user.EmailVerified, user.CreatedAt, null, user.IsGuest);
}
