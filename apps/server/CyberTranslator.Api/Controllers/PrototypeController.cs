using System.Security.Claims;
using CyberTranslator.Api.Authorization;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using CyberTranslator.Api.Services.Prototype;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/prototype")]
public sealed class PrototypeController : ControllerBase
{
    private readonly IPrototypeService _service;

    public PrototypeController(IPrototypeService service) => _service = service;

    [HttpPost("projects")]
    [RequirePermission(RbacPermissions.PrototypeUse)]
    public async Task<ActionResult<PrototypeProjectDetail>> CreateProject(
        CreatePrototypeProjectRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.CreateProjectAsync(GetUserId(), request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("projects")]
    [RequirePermission(RbacPermissions.PrototypeUse)]
    public async Task<ActionResult<IReadOnlyList<PrototypeProjectSummary>>> ListProjects(CancellationToken ct) =>
        Ok(await _service.ListProjectsAsync(GetUserId(), ct));

    [HttpGet("projects/{projectId:guid}")]
    [RequirePermission(RbacPermissions.PrototypeUse)]
    public async Task<ActionResult<PrototypeProjectDetail>> GetProject(Guid projectId, CancellationToken ct)
    {
        var project = await _service.GetProjectAsync(GetUserId(), projectId, ct);
        return project is null ? NotFound() : Ok(project);
    }

    [HttpPatch("projects/{projectId:guid}")]
    [RequirePermission(RbacPermissions.PrototypeUse)]
    public async Task<ActionResult<PrototypeProjectDetail>> UpdateProject(
        Guid projectId, UpdatePrototypeProjectRequest request, CancellationToken ct)
    {
        try
        {
            var project = await _service.UpdateProjectAsync(GetUserId(), projectId, request, ct);
            return project is null ? NotFound() : Ok(project);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("projects/{projectId:guid}")]
    [RequirePermission(RbacPermissions.PrototypeUse)]
    public async Task<IActionResult> DeleteProject(Guid projectId, CancellationToken ct) =>
        await _service.DeleteProjectAsync(GetUserId(), projectId, ct) ? NoContent() : NotFound();

    [HttpPost("projects/{projectId:guid}/generate")]
    [RequirePermission(RbacPermissions.PrototypeUse)]
    public async Task<ActionResult<PrototypeGenerationSummary>> Generate(
        Guid projectId, [FromBody] GeneratePrototypeRequest? request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.QueueGenerateAsync(
                GetUserId(), projectId, request ?? new GeneratePrototypeRequest(null, null, null), ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("generations/{generationId:guid}/confirm")]
    [RequirePermission(RbacPermissions.PrototypeUse)]
    public async Task<ActionResult<PrototypeGenerationDetail>> ConfirmPlan(
        Guid generationId, [FromBody] ConfirmPrototypePlanRequest request, CancellationToken ct)
    {
        try
        {
            var detail = await _service.ConfirmPlanAsync(GetUserId(), generationId, request, ct);
            return detail is null ? NotFound() : Ok(detail);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("generations/{generationId:guid}/resume")]
    [RequirePermission(RbacPermissions.PrototypeUse)]
    public async Task<ActionResult<PrototypeGenerationDetail>> ResumeScreens(
        Guid generationId, [FromBody] ResumePrototypeScreensRequest? request, CancellationToken ct)
    {
        try
        {
            var detail = await _service.ResumeScreensAsync(
                GetUserId(), generationId, request ?? new ResumePrototypeScreensRequest(null), ct);
            return detail is null ? NotFound() : Ok(detail);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("generations/{generationId:guid}/plan")]
    [RequirePermission(RbacPermissions.PrototypeUse)]
    public async Task<ActionResult<PrototypeGenerationDetail>> UpdatePlan(
        Guid generationId, [FromBody] UpdatePrototypePlanRequest request, CancellationToken ct)
    {
        try
        {
            var detail = await _service.UpdatePlanAsync(GetUserId(), generationId, request, ct);
            return detail is null ? NotFound() : Ok(detail);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("generations/{generationId:guid}")]
    [RequirePermission(RbacPermissions.PrototypeUse)]
    public async Task<ActionResult<PrototypeGenerationDetail>> GetGeneration(Guid generationId, CancellationToken ct)
    {
        var gen = await _service.GetGenerationAsync(GetUserId(), generationId, ct);
        return gen is null ? NotFound() : Ok(gen);
    }

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : Guid.Empty;
    }
}
