using CyberTranslator.Infrastructure.Abstractions;
using System.Security.Claims;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/assistant")]
public sealed class AssistantController : ControllerBase
{
    private readonly IAssistantStore _store;

    public AssistantController(IAssistantStore store)
    {
        _store = store;
    }

    [HttpGet("sessions")]
    public async Task<ActionResult<IReadOnlyList<AssistantSessionItem>>> ListSessions(CancellationToken ct)
    {
        var sessions = await _store.ListSessionsAsync(GetUserId(), ct);
        return Ok(sessions.Select(MapSession).ToList());
    }

    [HttpPost("sessions")]
    public async Task<ActionResult<AssistantSessionItem>> CreateSession(
        CreateAssistantSessionRequest request,
        CancellationToken ct)
    {
        var session = await _store.CreateSessionAsync(GetUserId(), request.Title, ct);
        return Ok(MapSession(session));
    }

    [HttpGet("sessions/{id:guid}")]
    public async Task<ActionResult<AssistantSessionItem>> GetSession(Guid id, CancellationToken ct)
    {
        var session = await _store.GetSessionAsync(GetUserId(), id, ct);
        return session is null ? NotFound() : Ok(MapSession(session));
    }

    [HttpPatch("sessions/{id:guid}")]
    public async Task<ActionResult<AssistantSessionItem>> UpdateSession(
        Guid id,
        UpdateAssistantSessionRequest request,
        CancellationToken ct)
    {
        var session = await _store.GetSessionAsync(GetUserId(), id, ct);
        if (session is null) return NotFound();

        var title = request.Title.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            return BadRequest(new { message = "标题不能为空。" });
        }

        session.Title = title.Length > 200 ? title[..200] : title;
        await _store.UpdateSessionAsync(session, ct);
        return Ok(MapSession(session));
    }

    [HttpDelete("sessions/{id:guid}")]
    public async Task<IActionResult> DeleteSession(Guid id, CancellationToken ct)
    {
        return await _store.DeleteSessionAsync(GetUserId(), id, ct) ? NoContent() : NotFound();
    }

    [HttpGet("sessions/{id:guid}/messages")]
    public async Task<ActionResult<IReadOnlyList<AssistantMessageItem>>> ListMessages(Guid id, CancellationToken ct)
    {
        var session = await _store.GetSessionAsync(GetUserId(), id, ct);
        if (session is null) return NotFound();

        var messages = await _store.ListMessagesAsync(id, 100, ct);
        return Ok(messages.Select(MapMessage).ToList());
    }

    private static AssistantSessionItem MapSession(AssistantSessionEntity s) =>
        new(s.Id, s.Title, ToOffset(s.CreatedAt), s.UpdatedAt is null ? null : ToOffset(s.UpdatedAt.Value));

    private static AssistantMessageItem MapMessage(AssistantMessageEntity m) =>
        new(m.Id, m.SessionId, m.Role, m.Content, ToOffset(m.CreatedAt));

    private static DateTimeOffset ToOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
    }
}
