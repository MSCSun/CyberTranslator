namespace CyberTranslator.Api.Models;

public sealed record RoleItem(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    bool IsSystem,
    IReadOnlyList<string> PermissionCodes,
    DateTimeOffset CreatedAt);

public sealed record PermissionItem(
    Guid Id,
    string Code,
    string Name,
    string Module,
    string? Description);

public sealed record UserAccessProfile(
    Guid UserId,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions);

public sealed record CreateRoleRequest(string Code, string Name, string? Description);

public sealed record UpdateRoleRequest(string Name, string? Description);

public sealed record SetRolePermissionsRequest(IReadOnlyList<string> PermissionCodes);

public sealed record SetUserRolesRequest(IReadOnlyList<string> RoleCodes);
