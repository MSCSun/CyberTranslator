using System.Security.Claims;
using CyberTranslator.Api.Authorization;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/prototype-skills")]
public sealed class PrototypeSkillController : ControllerBase
{
    private readonly IPrototypeSkillService _service;

    public PrototypeSkillController(IPrototypeSkillService service) => _service = service;

    [HttpGet]
    [RequirePermission(RbacPermissions.PrototypeUse)]
    public async Task<ActionResult<IReadOnlyList<PrototypeSkillItem>>> List([FromQuery] string? tag, CancellationToken ct) =>
        Ok(await _service.ListAsync(GetUserId(), tag, ct));

    [HttpGet("{id:guid}")]
    [RequirePermission(RbacPermissions.PrototypeUse)]
    public async Task<ActionResult<PrototypeSkillItem>> Get(Guid id, CancellationToken ct)
    {
        var item = await _service.GetAsync(GetUserId(), id, ct);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost]
    [RequirePermission(RbacPermissions.PrototypeSkillsManage)]
    public async Task<ActionResult<PrototypeSkillItem>> Create(CreatePrototypeSkillRequest request, CancellationToken ct)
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
    [RequirePermission(RbacPermissions.PrototypeSkillsManage)]
    public async Task<ActionResult<PrototypeSkillItem>> Update(Guid id, UpdatePrototypeSkillRequest request, CancellationToken ct)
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
    [RequirePermission(RbacPermissions.PrototypeSkillsManage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var deleted = await _service.DeleteAsync(GetUserId(), id, ct);
        return deleted ? NoContent() : NotFound(new { message = "SKILL 不存在或为系统默认模板，无法删除。" });
    }

    [HttpPost("generate")]
    [RequirePermission(RbacPermissions.PrototypeSkillsManage)]
    public async Task<ActionResult<GeneratedPrototypeSkillDraft>> Generate(GeneratePrototypeSkillRequest request, CancellationToken ct)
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
