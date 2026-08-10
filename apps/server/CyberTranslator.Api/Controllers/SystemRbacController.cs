using System.Security.Claims;
using CyberTranslator.Api.Authorization;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/system")]
public sealed class SystemRbacController : ControllerBase
{
    private readonly IRbacService _rbac;

    public SystemRbacController(IRbacService rbac)
    {
        _rbac = rbac;
    }

    [HttpGet("rbac/me")]
    public async Task<ActionResult<UserAccessProfile>> MyAccess(CancellationToken ct)
    {
        return Ok(await _rbac.GetUserAccessAsync(GetUserId(), ct));
    }

    [HttpGet("roles")]
    [RequirePermission(RbacPermissions.RolesRead)]
    public async Task<ActionResult<IReadOnlyList<RoleItem>>> ListRoles(CancellationToken ct)
    {
        return Ok(await _rbac.ListRolesAsync(ct));
    }

    [HttpPost("roles")]
    [RequirePermission(RbacPermissions.RolesWrite)]
    public async Task<ActionResult<RoleItem>> CreateRole(CreateRoleRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _rbac.CreateRoleAsync(request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("roles/{id:guid}")]
    [RequirePermission(RbacPermissions.RolesWrite)]
    public async Task<ActionResult<RoleItem>> UpdateRole(Guid id, UpdateRoleRequest request, CancellationToken ct)
    {
        var role = await _rbac.UpdateRoleAsync(id, request, ct);
        return role is null ? NotFound() : Ok(role);
    }

    [HttpDelete("roles/{id:guid}")]
    [RequirePermission(RbacPermissions.RolesWrite)]
    public async Task<IActionResult> DeleteRole(Guid id, CancellationToken ct)
    {
        try
        {
            return await _rbac.DeleteRoleAsync(id, ct) ? NoContent() : NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("roles/{id:guid}/permissions")]
    [RequirePermission(RbacPermissions.RolesWrite)]
    public async Task<ActionResult<RoleItem>> SetRolePermissions(
        Guid id,
        SetRolePermissionsRequest request,
        CancellationToken ct)
    {
        var role = await _rbac.SetRolePermissionsAsync(id, request, ct);
        return role is null ? NotFound() : Ok(role);
    }

    [HttpGet("permissions")]
    [RequirePermission(RbacPermissions.PermissionsRead)]
    public async Task<ActionResult<IReadOnlyList<PermissionItem>>> ListPermissions(CancellationToken ct)
    {
        return Ok(await _rbac.ListPermissionsAsync(ct));
    }

    [HttpPut("users/{userId:guid}/roles")]
    [RequirePermission(RbacPermissions.RbacAssign)]
    public async Task<IActionResult> SetUserRoles(
        Guid userId,
        SetUserRolesRequest request,
        CancellationToken ct)
    {
        try
        {
            await _rbac.SetUserRolesAsync(userId, request, ct);
            return Ok(new { message = "用户角色已更新。" });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("guest-access")]
    [RequirePermission(RbacPermissions.RolesWrite)]
    public async Task<ActionResult<GuestAccessDto>> GetGuestAccess(
        [FromServices] IGuestAccessService guestAccess,
        CancellationToken ct)
    {
        return Ok(await guestAccess.GetAsync(ct));
    }

    [HttpPut("guest-access")]
    [RequirePermission(RbacPermissions.RolesWrite)]
    public async Task<ActionResult<GuestAccessDto>> UpdateGuestAccess(
        UpdateGuestAccessRequest request,
        [FromServices] IGuestAccessService guestAccess,
        CancellationToken ct)
    {
        return Ok(await guestAccess.UpdateAsync(request, ct));
    }

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
    }
}
