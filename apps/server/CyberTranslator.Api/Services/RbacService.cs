using CyberTranslator.Api.Models;
using SqlSugar;

namespace CyberTranslator.Api.Services;

public interface IRbacService
{
    Task EnsureSeededAsync(CancellationToken ct = default);
    Task<UserAccessProfile> GetUserAccessAsync(Guid userId, CancellationToken ct = default);
    Task<bool> HasPermissionAsync(Guid userId, string permissionCode, CancellationToken ct = default);
    Task<bool> HasAnyPermissionAsync(Guid userId, IEnumerable<string> permissionCodes, CancellationToken ct = default);
    Task<IReadOnlyList<RoleItem>> ListRolesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<PermissionItem>> ListPermissionsAsync(CancellationToken ct = default);
    Task<RoleItem> CreateRoleAsync(CreateRoleRequest request, CancellationToken ct = default);
    Task<RoleItem?> UpdateRoleAsync(Guid roleId, UpdateRoleRequest request, CancellationToken ct = default);
    Task<bool> DeleteRoleAsync(Guid roleId, CancellationToken ct = default);
    Task<RoleItem?> SetRolePermissionsAsync(Guid roleId, SetRolePermissionsRequest request, CancellationToken ct = default);
    Task SetUserRolesAsync(Guid userId, SetUserRolesRequest request, CancellationToken ct = default);
    Task AssignDefaultRoleAsync(Guid userId, CancellationToken ct = default);
    Task AssignGuestRoleAsync(Guid userId, CancellationToken ct = default);
    Task SyncLegacyUserRoleFieldAsync(Guid userId, CancellationToken ct = default);
}

public sealed class RbacService : IRbacService
{
    private readonly ISqlSugarClient _db;
    private readonly ILogger<RbacService> _logger;

    public RbacService(ISqlSugarClient db, ILogger<RbacService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task EnsureSeededAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var permissionMap = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);

        foreach (var (code, name, module, description) in RbacPermissions.Catalog)
        {
            var existing = await _db.Queryable<PermissionEntity>().FirstAsync(p => p.Code == code);
            if (existing is null)
            {
                existing = new PermissionEntity
                {
                    Id = Guid.NewGuid(),
                    Code = code,
                    Name = name,
                    Module = module,
                    Description = description,
                    CreatedAt = now
                };
                await _db.Insertable(existing).ExecuteCommandAsync();
            }

            permissionMap[code] = existing.Id;
        }

        var roleMap = await EnsureSystemRolesAsync(now, ct);
        await EnsureRolePermissionMapAsync(roleMap, permissionMap, ct);
        await MigrateLegacyUserRolesAsync(roleMap, ct);
    }

    public async Task<UserAccessProfile> GetUserAccessAsync(Guid userId, CancellationToken ct = default)
    {
        var roles = await GetUserRoleCodesAsync(userId, ct);
        var permissions = await GetUserPermissionCodesAsync(userId, roles, ct);
        return new UserAccessProfile(userId, roles, permissions);
    }

    public async Task<bool> HasPermissionAsync(Guid userId, string permissionCode, CancellationToken ct = default)
    {
        var access = await GetUserAccessAsync(userId, ct);
        return access.Permissions.Contains(permissionCode, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<bool> HasAnyPermissionAsync(Guid userId, IEnumerable<string> permissionCodes, CancellationToken ct = default)
    {
        var access = await GetUserAccessAsync(userId, ct);
        var set = access.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return permissionCodes.Any(code => set.Contains(code));
    }

    public async Task<IReadOnlyList<RoleItem>> ListRolesAsync(CancellationToken ct = default)
    {
        var roles = await _db.Queryable<RoleEntity>().OrderBy(r => r.IsSystem, OrderByType.Desc)
            .OrderBy(r => r.Code).ToListAsync();
        var result = new List<RoleItem>();
        foreach (var role in roles)
        {
            result.Add(await ToRoleItemAsync(role, ct));
        }
        return result;
    }

    public async Task<IReadOnlyList<PermissionItem>> ListPermissionsAsync(CancellationToken ct = default)
    {
        var items = await _db.Queryable<PermissionEntity>()
            .OrderBy(p => p.Module)
            .OrderBy(p => p.Code)
            .ToListAsync();
        return items.Select(p => new PermissionItem(p.Id, p.Code, p.Name, p.Module, p.Description)).ToList();
    }

    public async Task<RoleItem> CreateRoleAsync(CreateRoleRequest request, CancellationToken ct = default)
    {
        var code = request.Code.Trim();
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new InvalidOperationException("角色编码不能为空。");
        }

        if (await _db.Queryable<RoleEntity>().AnyAsync(r => r.Code == code))
        {
            throw new InvalidOperationException("角色编码已存在。");
        }

        var role = new RoleEntity
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            IsSystem = false,
            CreatedAt = DateTime.UtcNow
        };
        await _db.Insertable(role).ExecuteCommandAsync();
        return await ToRoleItemAsync(role, ct);
    }

    public async Task<RoleItem?> UpdateRoleAsync(Guid roleId, UpdateRoleRequest request, CancellationToken ct = default)
    {
        var role = await _db.Queryable<RoleEntity>().FirstAsync(r => r.Id == roleId);
        if (role is null) return null;

        role.Name = request.Name.Trim();
        role.Description = request.Description?.Trim();
        role.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(role).ExecuteCommandAsync();
        return await ToRoleItemAsync(role, ct);
    }

    public async Task<bool> DeleteRoleAsync(Guid roleId, CancellationToken ct = default)
    {
        var role = await _db.Queryable<RoleEntity>().FirstAsync(r => r.Id == roleId);
        if (role is null) return false;
        if (role.IsSystem)
        {
            throw new InvalidOperationException("系统内置角色不可删除。");
        }

        await _db.Deleteable<UserRoleEntity>().Where(x => x.RoleId == roleId).ExecuteCommandAsync();
        await _db.Deleteable<RolePermissionEntity>().Where(x => x.RoleId == roleId).ExecuteCommandAsync();
        await _db.Deleteable<RoleEntity>().Where(x => x.Id == roleId).ExecuteCommandAsync();
        return true;
    }

    public async Task<RoleItem?> SetRolePermissionsAsync(
        Guid roleId, SetRolePermissionsRequest request, CancellationToken ct = default)
    {
        var role = await _db.Queryable<RoleEntity>().FirstAsync(r => r.Id == roleId);
        if (role is null) return null;

        var permissions = await _db.Queryable<PermissionEntity>()
            .Where(p => request.PermissionCodes.Contains(p.Code))
            .ToListAsync();

        await _db.Deleteable<RolePermissionEntity>().Where(x => x.RoleId == roleId).ExecuteCommandAsync();
        if (permissions.Count > 0)
        {
            var links = permissions.Select(p => new RolePermissionEntity
            {
                Id = Guid.NewGuid(),
                RoleId = roleId,
                PermissionId = p.Id
            }).ToList();
            await _db.Insertable(links).ExecuteCommandAsync();
        }

        role.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(role).ExecuteCommandAsync();
        return await ToRoleItemAsync(role, ct);
    }

    public async Task SetUserRolesAsync(Guid userId, SetUserRolesRequest request, CancellationToken ct = default)
    {
        var user = await _db.Queryable<UserEntity>().FirstAsync(u => u.Id == userId);
        if (user is null)
        {
            throw new InvalidOperationException("用户不存在。");
        }

        if (user.IsGuest)
        {
            throw new InvalidOperationException("游客账号不可更改角色。");
        }

        var roles = await _db.Queryable<RoleEntity>()
            .Where(r => request.RoleCodes.Contains(r.Code))
            .ToListAsync();
        if (roles.Count == 0)
        {
            throw new InvalidOperationException("至少选择一个有效角色。");
        }

        await _db.Deleteable<UserRoleEntity>().Where(x => x.UserId == userId).ExecuteCommandAsync();
        var now = DateTime.UtcNow;
        await _db.Insertable(roles.Select(r => new UserRoleEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleId = r.Id,
            CreatedAt = now
        }).ToList()).ExecuteCommandAsync();

        await SyncLegacyUserRoleFieldAsync(userId, ct);
    }

    public async Task AssignDefaultRoleAsync(Guid userId, CancellationToken ct = default)
    {
        var userRole = await _db.Queryable<RoleEntity>().FirstAsync(r => r.Code == RbacPermissions.RoleUser);
        if (userRole is null) return;

        var exists = await _db.Queryable<UserRoleEntity>()
            .AnyAsync(x => x.UserId == userId && x.RoleId == userRole.Id);
        if (exists) return;

        await _db.Insertable(new UserRoleEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleId = userRole.Id,
            CreatedAt = DateTime.UtcNow
        }).ExecuteCommandAsync();

        await SyncLegacyUserRoleFieldAsync(userId, ct);
    }

    public async Task AssignGuestRoleAsync(Guid userId, CancellationToken ct = default)
    {
        var guestRole = await _db.Queryable<RoleEntity>().FirstAsync(r => r.Code == RbacPermissions.RoleGuest);
        if (guestRole is null)
        {
            throw new InvalidOperationException("游客角色未初始化。");
        }

        await _db.Deleteable<UserRoleEntity>().Where(x => x.UserId == userId).ExecuteCommandAsync();
        await _db.Insertable(new UserRoleEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleId = guestRole.Id,
            CreatedAt = DateTime.UtcNow
        }).ExecuteCommandAsync();

        await _db.Updateable<UserEntity>()
            .SetColumns(u => new UserEntity { Role = RbacPermissions.RoleGuest, UpdatedAt = DateTime.UtcNow })
            .Where(u => u.Id == userId)
            .ExecuteCommandAsync();
    }

    public async Task SyncLegacyUserRoleFieldAsync(Guid userId, CancellationToken ct = default)
    {
        var roles = await GetUserRoleCodesAsync(userId, ct);
        var primary = roles.FirstOrDefault() ?? RbacPermissions.RoleUser;
        await _db.Updateable<UserEntity>()
            .SetColumns(u => new UserEntity { Role = primary, UpdatedAt = DateTime.UtcNow })
            .Where(u => u.Id == userId)
            .ExecuteCommandAsync();
    }

    private async Task<Dictionary<string, Guid>> EnsureSystemRolesAsync(DateTime now, CancellationToken ct)
    {
        var definitions = new[]
        {
            (RbacPermissions.RoleSuperAdmin, "超级管理员", "拥有全部权限"),
            (RbacPermissions.RoleAdmin, "管理员", "用户与系统配置管理"),
            (RbacPermissions.RoleUser, "普通用户", "默认业务功能权限"),
            (RbacPermissions.RoleGuest, "游客", "临时访客，权限由管理员配置")
        };

        var map = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, name, description) in definitions)
        {
            var role = await _db.Queryable<RoleEntity>().FirstAsync(r => r.Code == code);
            if (role is null)
            {
                role = new RoleEntity
                {
                    Id = Guid.NewGuid(),
                    Code = code,
                    Name = name,
                    Description = description,
                    IsSystem = true,
                    CreatedAt = now
                };
                await _db.Insertable(role).ExecuteCommandAsync();
            }

            map[code] = role.Id;
        }

        return map;
    }

    private async Task EnsureRolePermissionMapAsync(
        Dictionary<string, Guid> roleMap,
        Dictionary<string, Guid> permissionMap,
        CancellationToken ct)
    {
        var userPerms = new[]
        {
            RbacPermissions.UsersReadSelf,
            RbacPermissions.UsersWriteSelf,
            RbacPermissions.UsersPasswordSelf,
            RbacPermissions.TranslationUse,
            RbacPermissions.PhrasesRead,
            RbacPermissions.PhrasesWrite,
            RbacPermissions.NovelUse,
            RbacPermissions.WritingSettingsRead,
            RbacPermissions.MenuHome,
            RbacPermissions.MenuTranslationTranslate,
            RbacPermissions.MenuTranslationHistory,
            RbacPermissions.MenuTranslationFavorites,
            RbacPermissions.MenuTranslationPhrases,
            RbacPermissions.MenuWritingBooks,
            RbacPermissions.MenuWritingNovel,
            RbacPermissions.MenuWritingShortStory,
            RbacPermissions.MenuWritingShortStorySkills,
            RbacPermissions.MenuWritingShortStoryBatch,
            RbacPermissions.ShortStorySkillsManage,
            RbacPermissions.ShortStoryBatchManage,
            RbacPermissions.MenuWritingSettings,
            RbacPermissions.MusicUse,
            RbacPermissions.MenuMusicProjects,
            RbacPermissions.MenuMusicStudio,
            RbacPermissions.MenuMusicSkills,
            RbacPermissions.MusicSkillsManage,
            RbacPermissions.DramaUse,
            RbacPermissions.MenuDramaProjects,
            RbacPermissions.MenuDramaStudio,
            RbacPermissions.MenuDramaSkills,
            RbacPermissions.DramaSkillsManage,
            RbacPermissions.PrototypeUse,
            RbacPermissions.MenuPrototypeStudio,
            RbacPermissions.MenuPrototypeSkills,
            RbacPermissions.PrototypeSkillsManage,
            RbacPermissions.MenuSystemUsers,
            RbacPermissions.MenuSystemModels,
            RbacPermissions.ModelsRead,
            RbacPermissions.ModelsWrite,
            RbacPermissions.ExternalAgentRun,
            RbacPermissions.MenuExternalAgent,
            RbacPermissions.KnowledgeUse,
            RbacPermissions.MenuKnowledge,
            RbacPermissions.MenuKnowledgeAssets
        };

        var adminExtra = new[]
        {
            RbacPermissions.UsersReadAll,
            RbacPermissions.UsersWriteAll,
            RbacPermissions.UsersPasswordReset,
            RbacPermissions.RolesRead,
            RbacPermissions.RolesWrite,
            RbacPermissions.PermissionsRead,
            RbacPermissions.RbacAssign,
            RbacPermissions.WritingSettingsWrite,
            RbacPermissions.MusicProvidersRead,
            RbacPermissions.MusicProvidersWrite,
            RbacPermissions.MenuMusicProviders,
            RbacPermissions.MenuMusicSkills,
            RbacPermissions.MusicSkillsManage,
            RbacPermissions.DramaProvidersRead,
            RbacPermissions.DramaProvidersWrite,
            RbacPermissions.MenuDramaProviders,
            RbacPermissions.MenuDramaSkills,
            RbacPermissions.DramaSkillsManage,
            RbacPermissions.MenuPrototypeSkills,
            RbacPermissions.PrototypeSkillsManage,
            RbacPermissions.MenuSystemRoles,
            RbacPermissions.MenuSystemPermissions,
            RbacPermissions.MenuSystemSessions,
            RbacPermissions.SessionsReadAll,
            RbacPermissions.SessionsRevoke,
            RbacPermissions.MenuSystemOperationLogs,
            RbacPermissions.OperationLogsReadAll,
            RbacPermissions.ExternalAgentManage,
            RbacPermissions.MenuExternalAgentSettings
        };

        await SyncRolePermissionsAsync(roleMap[RbacPermissions.RoleUser], userPerms, permissionMap);
        await SyncRolePermissionsAsync(
            roleMap[RbacPermissions.RoleAdmin],
            userPerms.Concat(adminExtra).Distinct(StringComparer.OrdinalIgnoreCase),
            permissionMap);
        await SyncRolePermissionsAsync(roleMap[RbacPermissions.RoleSuperAdmin], permissionMap.Keys, permissionMap);

        var guestPerms = new[]
        {
            RbacPermissions.UsersReadSelf,
            RbacPermissions.MenuHome
        };
        await SyncRolePermissionsAsync(roleMap[RbacPermissions.RoleGuest], guestPerms, permissionMap);
    }

    private async Task SyncRolePermissionsAsync(
        Guid roleId,
        IEnumerable<string> permissionCodes,
        Dictionary<string, Guid> permissionMap)
    {
        var existingCodes = await _db.Queryable<RolePermissionEntity>()
            .InnerJoin<PermissionEntity>((rp, p) => rp.PermissionId == p.Id)
            .Where((rp, p) => rp.RoleId == roleId)
            .Select((rp, p) => p.Code)
            .ToListAsync();

        var existingSet = existingCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var links = permissionCodes
            .Where(code => permissionMap.ContainsKey(code) && !existingSet.Contains(code))
            .Select(code => new RolePermissionEntity
            {
                Id = Guid.NewGuid(),
                RoleId = roleId,
                PermissionId = permissionMap[code]
            }).ToList();

        if (links.Count > 0)
        {
            await _db.Insertable(links).ExecuteCommandAsync();
        }
    }

    private async Task MigrateLegacyUserRolesAsync(Dictionary<string, Guid> roleMap, CancellationToken ct)
    {
        var users = await _db.Queryable<UserEntity>().ToListAsync();
        foreach (var user in users)
        {
            var hasRoles = await _db.Queryable<UserRoleEntity>().AnyAsync(x => x.UserId == user.Id);
            if (hasRoles) continue;

            var legacyCode = string.IsNullOrWhiteSpace(user.Role) ? RbacPermissions.RoleUser : user.Role;
            if (!roleMap.TryGetValue(legacyCode, out var roleId))
            {
                roleId = roleMap[RbacPermissions.RoleUser];
            }

            await _db.Insertable(new UserRoleEntity
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                RoleId = roleId,
                CreatedAt = DateTime.UtcNow
            }).ExecuteCommandAsync();
        }
    }

    private async Task<IReadOnlyList<string>> GetUserRoleCodesAsync(Guid userId, CancellationToken ct)
    {
        return await _db.Queryable<UserRoleEntity>()
            .InnerJoin<RoleEntity>((ur, r) => ur.RoleId == r.Id)
            .Where((ur, r) => ur.UserId == userId)
            .OrderBy((ur, r) => r.Code)
            .Select((ur, r) => r.Code)
            .ToListAsync();
    }

    private async Task<IReadOnlyList<string>> GetUserPermissionCodesAsync(
        Guid userId,
        IReadOnlyList<string> roleCodes,
        CancellationToken ct)
    {
        if (roleCodes.Contains(RbacPermissions.RoleSuperAdmin, StringComparer.OrdinalIgnoreCase))
        {
            return RbacPermissions.AllCodes.ToList();
        }

        return await _db.Queryable<UserRoleEntity>()
            .InnerJoin<RolePermissionEntity>((ur, rp) => ur.RoleId == rp.RoleId)
            .InnerJoin<PermissionEntity>((ur, rp, p) => rp.PermissionId == p.Id)
            .Where((ur, rp, p) => ur.UserId == userId)
            .Select((ur, rp, p) => p.Code)
            .Distinct()
            .ToListAsync();
    }

    private async Task<RoleItem> ToRoleItemAsync(RoleEntity role, CancellationToken ct)
    {
        var permissionCodes = await _db.Queryable<RolePermissionEntity>()
            .InnerJoin<PermissionEntity>((rp, p) => rp.PermissionId == p.Id)
            .Where((rp, p) => rp.RoleId == role.Id)
            .Select((rp, p) => p.Code)
            .ToListAsync();

        return new RoleItem(
            role.Id,
            role.Code,
            role.Name,
            role.Description,
            role.IsSystem,
            permissionCodes,
            new DateTimeOffset(DateTime.SpecifyKind(role.CreatedAt, DateTimeKind.Utc)));
    }
}
