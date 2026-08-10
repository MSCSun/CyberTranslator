using System.Security.Claims;
using CyberTranslator.Api.Authorization;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/short-story-skills")]
public sealed class ShortStorySkillController : ControllerBase
{
    private readonly IShortStorySkillService _service;

    public ShortStorySkillController(IShortStorySkillService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ShortStorySkillItem>>> List([FromQuery] string? tag, CancellationToken ct)
    {
        return Ok(await _service.ListAsync(GetUserId(), tag, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ShortStorySkillItem>> Get(Guid id, CancellationToken ct)
    {
        var item = await _service.GetAsync(GetUserId(), id, ct);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost]
    [RequirePermission(RbacPermissions.ShortStorySkillsManage)]
    public async Task<ActionResult<ShortStorySkillItem>> Create(CreateShortStorySkillRequest request, CancellationToken ct)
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
    [RequirePermission(RbacPermissions.ShortStorySkillsManage)]
    public async Task<ActionResult<ShortStorySkillItem>> Update(Guid id, UpdateShortStorySkillRequest request, CancellationToken ct)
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
    [RequirePermission(RbacPermissions.ShortStorySkillsManage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var deleted = await _service.DeleteAsync(GetUserId(), id, ct);
        if (!deleted)
        {
            return NotFound(new { message = "SKILL 不存在或为系统默认模板，无法删除。" });
        }
        return NoContent();
    }

    [HttpPost("generate")]
    [RequirePermission(RbacPermissions.ShortStorySkillsManage)]
    public async Task<ActionResult<GeneratedShortStorySkillDraft>> Generate(
        GenerateShortStorySkillRequest request, CancellationToken ct)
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

    [HttpPost("combine-preview")]
    public async Task<ActionResult<ShortStorySkillCombinePreviewResult>> CombinePreview(
        ShortStorySkillCombinePreviewRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.CombinePreviewAsync(GetUserId(), request, ct));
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
