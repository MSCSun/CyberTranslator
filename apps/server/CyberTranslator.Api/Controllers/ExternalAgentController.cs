using System.Security.Claims;
using CyberTranslator.Api.Authorization;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using CyberTranslator.Api.Services.ExternalAgent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/external-agent")]
public sealed class ExternalAgentController : ControllerBase
{
    private readonly IExternalAgentService _service;

    public ExternalAgentController(IExternalAgentService service)
    {
        _service = service;
    }

    [HttpGet("settings")]
    [RequirePermission(RbacPermissions.ExternalAgentManage)]
    public async Task<ActionResult<ExternalAgentSettingsDto>> GetSettings(CancellationToken ct)
        => Ok(await _service.GetSettingsAsync(ct));

    [HttpPut("settings")]
    [RequirePermission(RbacPermissions.ExternalAgentManage)]
    public async Task<ActionResult<ExternalAgentSettingsDto>> UpdateSettings(
        [FromBody] UpdateExternalAgentSettingsRequest request,
        CancellationToken ct)
        => Ok(await _service.UpdateSettingsAsync(request, ct));

    [HttpPost("jobs")]
    [RequirePermission(RbacPermissions.ExternalAgentRun)]
    public async Task<ActionResult<ExternalAgentJobDto>> CreateJob(
        [FromBody] CreateExternalAgentJobRequest request,
        CancellationToken ct)
    {
        try
        {
            return Ok(await _service.CreateJobAsync(GetUserId(), request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("jobs")]
    [RequirePermission(RbacPermissions.ExternalAgentRun)]
    public async Task<ActionResult<IReadOnlyList<ExternalAgentJobDto>>> ListJobs(
        [FromQuery] int take = 30,
        CancellationToken ct = default)
        => Ok(await _service.ListJobsAsync(GetUserId(), take, ct));

    [HttpGet("jobs/{id:guid}")]
    [RequirePermission(RbacPermissions.ExternalAgentRun)]
    public async Task<ActionResult<ExternalAgentJobDto>> GetJob(Guid id, CancellationToken ct)
    {
        var job = await _service.GetJobAsync(GetUserId(), id, ct);
        return job is null ? NotFound() : Ok(job);
    }

    [HttpGet("jobs/{id:guid}/result")]
    [RequirePermission(RbacPermissions.ExternalAgentRun)]
    public async Task<ActionResult<ExternalAgentResultDto>> GetResult(Guid id, CancellationToken ct)
    {
        var result = await _service.GetResultAsync(GetUserId(), id, ct);
        return result is null ? NotFound() : Ok(result);
    }

    private Guid GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? User.FindFirstValue("sub");
        return Guid.TryParse(raw, out var id)
            ? id
            : throw new InvalidOperationException("无效的用户身份");
    }
}
