using System.Security.Claims;
using CyberTranslator.Api.Authorization;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/music-skills")]
public sealed class MusicSkillController : ControllerBase
{
    private readonly IMusicSkillService _service;

    public MusicSkillController(IMusicSkillService service) => _service = service;

    [HttpGet]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<IReadOnlyList<MusicSkillItem>>> List([FromQuery] string? tag, CancellationToken ct) =>
        Ok(await _service.ListAsync(GetUserId(), tag, ct));

    [HttpGet("{id:guid}")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<MusicSkillItem>> Get(Guid id, CancellationToken ct)
    {
        var item = await _service.GetAsync(GetUserId(), id, ct);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost]
    [RequirePermission(RbacPermissions.MusicSkillsManage)]
    public async Task<ActionResult<MusicSkillItem>> Create(CreateMusicSkillRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.CreateAsync(GetUserId(), request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("{id:guid}")]
    [RequirePermission(RbacPermissions.MusicSkillsManage)]
    public async Task<ActionResult<MusicSkillItem>> Update(Guid id, UpdateMusicSkillRequest request, CancellationToken ct)
    {
        try
        {
            var item = await _service.UpdateAsync(GetUserId(), id, request, ct);
            return item is null ? NotFound() : Ok(item);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("{id:guid}")]
    [RequirePermission(RbacPermissions.MusicSkillsManage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var deleted = await _service.DeleteAsync(GetUserId(), id, ct);
        return deleted ? NoContent() : NotFound(new { message = "SKILL 不存在或为系统默认模板，无法删除。" });
    }

    [HttpPost("generate")]
    [RequirePermission(RbacPermissions.MusicSkillsManage)]
    public async Task<ActionResult<GeneratedMusicSkillDraft>> Generate(GenerateMusicSkillRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.GenerateFromHintAsync(GetUserId(), request.Hint, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
    }
}
