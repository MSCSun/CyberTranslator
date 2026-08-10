using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services.Publish;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/publish-platform")]
public sealed class PublishPlatformController : ControllerBase
{
    private readonly IPublishPlatformService _service;

    public PublishPlatformController(IPublishPlatformService service) => _service = service;

    [HttpGet("credentials")]
    public async Task<ActionResult<IReadOnlyList<PublishPlatformCredentialStatus>>> ListCredentials(CancellationToken ct)
        => Ok(await _service.ListCredentialStatusAsync(GetUserId(), ct));

    [HttpPut("credentials/wechat-mp")]
    public async Task<IActionResult> SaveWeChat(SaveWeChatMpCredentialRequest request, CancellationToken ct)
    {
        await _service.SaveWeChatCredentialAsync(GetUserId(), request, ct);
        return NoContent();
    }

    [HttpPost("novel/{novelId:guid}/{platform}/bind")]
    public async Task<IActionResult> Bind(
        Guid novelId, string platform, BindPublishPlatformRequest request, CancellationToken ct)
    {
        await _service.BindAsync(GetUserId(), novelId, platform, request, ct);
        return NoContent();
    }

    [HttpPost("novel/{novelId:guid}/{platform}/publish")]
    public async Task<ActionResult<PublishPlatformBatchResult>> Publish(
        Guid novelId, string platform, SubmitPlatformPublishRequest request, CancellationToken ct)
        => Ok(await _service.SubmitPublishAsync(GetUserId(), novelId, platform, request, null, ct));

    [HttpGet("novel/{novelId:guid}/tasks")]
    public async Task<ActionResult<IReadOnlyList<PublishPlatformTaskItem>>> ListTasks(
        Guid novelId, [FromQuery] string? platform, CancellationToken ct)
        => Ok(await _service.ListTasksAsync(GetUserId(), novelId, platform, ct));

    private Guid GetUserId() =>
        Guid.Parse(User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
}
