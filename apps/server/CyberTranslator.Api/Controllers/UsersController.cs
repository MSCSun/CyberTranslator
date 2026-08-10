using System.Security.Claims;
using CyberTranslator.Api.Authorization;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/users")]
public sealed class UsersController : ControllerBase
{
    private readonly IUserStore _users;
    private readonly IRbacService _rbac;

    public UsersController(IUserStore users, IRbacService rbac)
    {
        _users = users;
        _rbac = rbac;
    }

    [HttpGet]
    public async Task<ActionResult<PagedUsersResponse>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? keyword = null,
        CancellationToken ct = default)
    {
        var userId = GetUserId();
        if (await _rbac.HasPermissionAsync(userId, RbacPermissions.UsersReadAll, ct))
        {
            var result = await _users.ListAsync(page, pageSize, keyword, ct);
            var enriched = new List<UserListItem>();
            foreach (var item in result.Items)
            {
                var access = await _rbac.GetUserAccessAsync(item.Id, ct);
                enriched.Add(item with { Roles = access.Roles.ToList() });
            }
            return Ok(new PagedUsersResponse(enriched, result.Page, result.PageSize, result.Total));
        }

        if (!await _rbac.HasPermissionAsync(userId, RbacPermissions.UsersReadSelf, ct))
        {
            return Forbid();
        }

        var user = await _users.FindByIdAsync(userId);
        if (user is null) return NotFound();

        var selfAccess = await _rbac.GetUserAccessAsync(userId, ct);
        var selfItem = ToListItem(user) with { Roles = selfAccess.Roles.ToList() };
        return Ok(new PagedUsersResponse(new[] { selfItem }, 1, 1, 1));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<UserListItem>> Get(Guid id, CancellationToken ct = default)
    {
        if (!await CanAccessUserAsync(id, ct)) return Forbid();

        var user = await _users.FindByIdAsync(id);
        if (user is null) return NotFound();

        var access = await _rbac.GetUserAccessAsync(id, ct);
        return Ok(ToListItem(user) with { Roles = access.Roles.ToList() });
    }

    [HttpPut("me")]
    [RequirePermission(RbacPermissions.UsersWriteSelf)]
    public async Task<ActionResult<UserProfile>> UpdateMe(UpdateProfileRequest request, CancellationToken ct = default)
    {
        try
        {
            var userId = GetUserId();
            var user = await _users.FindByIdAsync(userId);
            if (user is null) return NotFound();

            var nickName = NormalizeNickName(request.NickName, user.NickName);
            var email = NormalizeEmail(request.Email, user.Email);
            await EnsureEmailAvailableAsync(email, userId, ct);

            if (!await _users.UpdateProfileAsync(userId, nickName, email, ct))
            {
                return NotFound();
            }

            return Ok(await BuildProfileAsync(userId, nickName, email, user.EmailVerified, user.IsGuest, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("{id:guid}")]
    [RequirePermission(RbacPermissions.UsersWriteAll)]
    public async Task<ActionResult<UserListItem>> UpdateUser(
        Guid id,
        AdminUpdateUserRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var user = await _users.FindByIdAsync(id);
            if (user is null) return NotFound();

            if (user.IsGuest && !string.IsNullOrWhiteSpace(request.Role) && request.Role.Trim() != RbacPermissions.RoleGuest)
            {
                throw new InvalidOperationException("游客账号不可更改角色。");
            }

            var nickName = NormalizeNickName(request.NickName, user.NickName);
            var email = NormalizeEmail(request.Email, user.Email);
            var role = user.IsGuest
                ? RbacPermissions.RoleGuest
                : (string.IsNullOrWhiteSpace(request.Role) ? user.Role : request.Role.Trim());
            var status = request.Status ?? user.Status;
            await EnsureEmailAvailableAsync(email, id, ct);

            if (!await _users.UpdateUserAsync(id, nickName, email, role, status, ct))
            {
                return NotFound();
            }

            if (!user.IsGuest && !string.IsNullOrWhiteSpace(request.Role))
            {
                await _rbac.SetUserRolesAsync(id, new SetUserRolesRequest(new[] { role }), ct);
            }

            var updated = await _users.FindByIdAsync(id);
            var access = await _rbac.GetUserAccessAsync(id, ct);
            return Ok(ToListItem(updated!) with { Roles = access.Roles.ToList() });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("me/change-password")]
    [RequirePermission(RbacPermissions.UsersPasswordSelf)]
    public async Task<IActionResult> ChangeMyPassword(ChangePasswordRequest request, CancellationToken ct = default)
    {
        try
        {
            if (!PasswordRules.IsStrong(request.NewPassword))
            {
                throw new InvalidOperationException(PasswordRules.RequirementMessage);
            }

            var userId = GetUserId();
            var user = await _users.FindByIdAsync(userId);
            if (user is null) return NotFound();
            if (user.IsGuest)
            {
                throw new InvalidOperationException("游客账号不支持修改密码。");
            }

            if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
            {
                throw new InvalidOperationException("当前密码不正确。");
            }

            var hash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            if (!await _users.UpdatePasswordHashAsync(userId, hash, ct))
            {
                return NotFound();
            }

            return Ok(new { message = "密码已更新。" });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/reset-password")]
    [RequirePermission(RbacPermissions.UsersPasswordReset)]
    public async Task<IActionResult> ResetPassword(
        Guid id,
        AdminResetPasswordRequest request,
        CancellationToken ct = default)
    {
        try
        {
            if (!PasswordRules.IsStrong(request.NewPassword))
            {
                throw new InvalidOperationException(PasswordRules.RequirementMessage);
            }

            var user = await _users.FindByIdAsync(id);
            if (user is null) return NotFound();
            if (user.IsGuest)
            {
                throw new InvalidOperationException("游客账号不支持重置密码。");
            }

            var hash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            if (!await _users.UpdatePasswordHashAsync(id, hash, ct))
            {
                return NotFound();
            }

            return Ok(new { message = "密码已重置。" });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("me")]
    public async Task<ActionResult<UserProfile>> Me(CancellationToken ct)
    {
        var userId = GetUserId();
        var user = await _users.FindByIdAsync(userId);
        if (user is null)
        {
            return NotFound();
        }

        return Ok(await BuildProfileAsync(userId, user.NickName, user.Email, user.EmailVerified, user.IsGuest, ct));
    }

    [HttpGet("preferences")]
    public async Task<ActionResult<UserPreference>> Preferences()
    {
        return Ok(await _users.GetPreferenceAsync(GetUserId()));
    }

    private async Task<UserProfile> BuildProfileAsync(
        Guid userId, string nickName, string email, bool emailVerified, bool isGuest, CancellationToken ct)
    {
        var access = await _rbac.GetUserAccessAsync(userId, ct);
        var primaryRole = access.Roles.FirstOrDefault() ?? RbacPermissions.RoleUser;
        return new UserProfile(
            userId,
            email,
            nickName,
            primaryRole,
            emailVerified,
            access.Roles.ToList(),
            access.Permissions.ToList(),
            isGuest);
    }

    private async Task EnsureEmailAvailableAsync(string email, Guid userId, CancellationToken ct)
    {
        if (await _users.IsEmailTakenAsync(email, userId, ct))
        {
            throw new InvalidOperationException("邮箱已被使用。");
        }
    }

    private async Task<bool> CanAccessUserAsync(Guid targetUserId, CancellationToken ct)
    {
        if (GetUserId() == targetUserId)
        {
            return await _rbac.HasPermissionAsync(GetUserId(), RbacPermissions.UsersReadSelf, ct);
        }

        return await _rbac.HasPermissionAsync(GetUserId(), RbacPermissions.UsersReadAll, ct);
    }

    private static string NormalizeNickName(string? value, string fallback)
    {
        var nickName = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        if (nickName.Length > 100)
        {
            throw new InvalidOperationException("昵称不能超过 100 个字符。");
        }

        return nickName;
    }

    private static string NormalizeEmail(string? value, string fallback)
    {
        var email = (string.IsNullOrWhiteSpace(value) ? fallback : value).Trim().ToLowerInvariant();
        if (!email.Contains('@') || email.Length > 256)
        {
            throw new InvalidOperationException("邮箱格式不正确。");
        }

        return email;
    }

    private static UserListItem ToListItem(UserAccount user) =>
        new(user.Id, user.Email, user.NickName, user.Role, user.Status, user.EmailVerified, user.CreatedAt, null, user.IsGuest);

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
    }
}
