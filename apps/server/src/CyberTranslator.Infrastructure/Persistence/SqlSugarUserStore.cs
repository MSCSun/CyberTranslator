using CyberTranslator.Core.Models;
using CyberTranslator.Core.Security;
using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarUserStore : IUserStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarUserStore(ISqlSugarClient db)
    {
        _db = db;
    }

    public async Task<UserAccount?> FindByEmailAsync(string email)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var entity = await _db.Queryable<UserEntity>().FirstAsync(x => x.Email == normalizedEmail);
        return entity is null ? null : ToModel(entity);
    }

    public async Task<UserAccount?> FindByIdAsync(Guid id)
    {
        var entity = await _db.Queryable<UserEntity>().FirstAsync(x => x.Id == id);
        return entity is null ? null : ToModel(entity);
    }

    public async Task<UserAccount> CreateAsync(string email, string passwordHash, string nickName)
    {
        var now = DateTime.UtcNow;
        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = email.Trim().ToLowerInvariant(),
            PasswordHash = passwordHash,
            NickName = nickName,
            Role = "User",
            Status = 1,
            EmailVerified = true,
            IsGuest = false,
            CreatedAt = now
        };

        var preference = new UserPreferenceEntity
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            DefaultSourceLang = "en",
            DefaultTargetLang = "zh",
            SpeechRate = 1.0,
            VoiceName = "default",
            DefaultModelName = "qwen2:7b",
            Theme = "cyberpunk",
            AutoPlayTranslatedAudio = true,
            EnableDesktopNotification = true
        };

        await _db.Ado.BeginTranAsync();
        try
        {
            await _db.Insertable(user).ExecuteCommandAsync();
            await _db.Insertable(preference).ExecuteCommandAsync();
            await _db.Ado.CommitTranAsync();
        }
        catch
        {
            await _db.Ado.RollbackTranAsync();
            throw;
        }

        return ToModel(user);
    }

    public async Task<UserAccount> CreateGuestAsync(string email, string passwordHash, string nickName, DateTime expiresAtUtc)
    {
        var now = DateTime.UtcNow;
        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = email.Trim().ToLowerInvariant(),
            PasswordHash = passwordHash,
            NickName = nickName,
            Role = RoleNames.Guest,
            Status = 1,
            EmailVerified = true,
            IsGuest = true,
            GuestExpiresAt = expiresAtUtc,
            CreatedAt = now
        };

        var preference = new UserPreferenceEntity
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            DefaultSourceLang = "en",
            DefaultTargetLang = "zh",
            SpeechRate = 1.0,
            VoiceName = "default",
            DefaultModelName = "qwen2:7b",
            Theme = "cyberpunk",
            AutoPlayTranslatedAudio = true,
            EnableDesktopNotification = true
        };

        await _db.Ado.BeginTranAsync();
        try
        {
            await _db.Insertable(user).ExecuteCommandAsync();
            await _db.Insertable(preference).ExecuteCommandAsync();
            await _db.Ado.CommitTranAsync();
        }
        catch
        {
            await _db.Ado.RollbackTranAsync();
            throw;
        }

        return ToModel(user);
    }

    public async Task<UserPreference> GetPreferenceAsync(Guid userId)
    {
        var entity = await _db.Queryable<UserPreferenceEntity>().FirstAsync(x => x.UserId == userId);
        if (entity is null)
        {
            entity = new UserPreferenceEntity
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                DefaultSourceLang = "en",
                DefaultTargetLang = "zh",
                SpeechRate = 1.0,
                VoiceName = "default",
                DefaultModelName = "qwen2:7b",
                Theme = "cyberpunk",
                AutoPlayTranslatedAudio = true,
                EnableDesktopNotification = true
            };
            await _db.Insertable(entity).ExecuteCommandAsync();
        }

        return new UserPreference(
            entity.UserId,
            entity.DefaultSourceLang ?? "en",
            entity.DefaultTargetLang ?? "zh",
            entity.SpeechRate,
            entity.VoiceName ?? "default",
            entity.DefaultModelName ?? "qwen2:7b",
            entity.AutoPlayTranslatedAudio,
            entity.EnableDesktopNotification);
    }

    public async Task<PagedUsersResponse> ListAsync(int page, int pageSize, string? keyword, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Queryable<UserEntity>();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            query = query.Where(u => u.Email.Contains(k) || (u.NickName != null && u.NickName.Contains(k)));
        }

        var total = await query.CountAsync();
        var entities = await query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedUsersResponse(
            entities.Select(ToListItem).ToList(),
            page,
            pageSize,
            total);
    }

    public async Task<bool> UpdateProfileAsync(Guid userId, string nickName, string email, CancellationToken ct = default)
    {
        var rows = await _db.Updateable<UserEntity>()
            .SetColumns(u => new UserEntity
            {
                NickName = nickName,
                Email = email.Trim().ToLowerInvariant(),
                UpdatedAt = DateTime.UtcNow
            })
            .Where(u => u.Id == userId)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<bool> UpdateUserAsync(Guid userId, string nickName, string email, string role, int status, CancellationToken ct = default)
    {
        var rows = await _db.Updateable<UserEntity>()
            .SetColumns(u => new UserEntity
            {
                NickName = nickName,
                Email = email.Trim().ToLowerInvariant(),
                Role = role,
                Status = status,
                UpdatedAt = DateTime.UtcNow
            })
            .Where(u => u.Id == userId)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<bool> UpdatePasswordHashAsync(Guid userId, string passwordHash, CancellationToken ct = default)
    {
        var rows = await _db.Updateable<UserEntity>()
            .SetColumns(u => new UserEntity
            {
                PasswordHash = passwordHash,
                UpdatedAt = DateTime.UtcNow
            })
            .Where(u => u.Id == userId)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<bool> IsEmailTakenAsync(string email, Guid? excludeUserId = null, CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var query = _db.Queryable<UserEntity>().Where(u => u.Email == normalized);
        if (excludeUserId.HasValue)
        {
            query = query.Where(u => u.Id != excludeUserId.Value);
        }

        return await query.AnyAsync();
    }

    private static UserListItem ToListItem(UserEntity entity) => new(
        entity.Id,
        entity.Email,
        entity.NickName ?? "Neon User",
        entity.Role,
        entity.Status,
        entity.EmailVerified,
        new DateTimeOffset(DateTime.SpecifyKind(entity.CreatedAt, DateTimeKind.Utc)),
        null,
        entity.IsGuest);

    private static UserAccount ToModel(UserEntity entity)
    {
        return new UserAccount(
            entity.Id,
            entity.Email,
            entity.PasswordHash,
            entity.NickName ?? "Neon User",
            entity.Role,
            entity.EmailVerified,
            new DateTimeOffset(DateTime.SpecifyKind(entity.CreatedAt, DateTimeKind.Utc)),
            entity.Status,
            entity.IsGuest,
            entity.GuestExpiresAt is null
                ? null
                : new DateTimeOffset(DateTime.SpecifyKind(entity.GuestExpiresAt.Value, DateTimeKind.Utc)));
    }
}

