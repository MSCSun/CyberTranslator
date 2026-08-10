using System.Security.Claims;
using CyberTranslator.Api.Authorization;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/system/login-sessions")]
public sealed class SystemLoginSessionController : ControllerBase
{
    private readonly ILoginSessionService _loginSessions;

    public SystemLoginSessionController(ILoginSessionService loginSessions)
    {
        _loginSessions = loginSessions;
    }

    [HttpGet]
    [RequirePermission(RbacPermissions.SessionsReadAll)]
    public async Task<ActionResult<PagedLoginSessionsResponse>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? keyword = null,
        [FromQuery] string? status = null,
        CancellationToken ct = default)
    {
        return Ok(await _loginSessions.ListSessionsAsync(page, pageSize, keyword, status, ct));
    }

    [HttpPost("{sessionId:guid}/revoke")]
    [RequirePermission(RbacPermissions.SessionsRevoke)]
    public async Task<IActionResult> Revoke(Guid sessionId, CancellationToken ct)
    {
        await _loginSessions.RevokeSessionAsync(sessionId, GetUserId(), ct);
        return Ok(new { message = "已强制下线该登录会话。" });
    }

    [HttpPost("user/{userId:guid}/revoke-all")]
    [RequirePermission(RbacPermissions.SessionsRevoke)]
    public async Task<IActionResult> RevokeAllForUser(Guid userId, CancellationToken ct)
    {
        await _loginSessions.RevokeAllSessionsForUserAsync(userId, GetUserId(), ct);
        return Ok(new { message = "已强制下线该用户的全部会话。" });
    }

    private Guid GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue(ClaimTypes.Name)
            ?? User.FindFirstValue("sub");
        return Guid.TryParse(raw, out var userId)
            ? userId
            : throw new UnauthorizedAccessException("无法识别当前用户。");
    }
}
