using System.Security.Claims;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services.Fanqie;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/fanqie")]
public sealed class FanqieController : ControllerBase
{
    private readonly IFanqiePublishService _service;

    public FanqieController(IFanqiePublishService service) => _service = service;

    [HttpPut("credential")]
    public async Task<IActionResult> SaveCredential(SaveFanqieCredentialRequest request, CancellationToken ct)
    {
        try
        {
            await _service.SaveCredentialAsync(GetUserId(), request, ct);
            return Ok(await _service.GetCredentialStatusAsync(GetUserId(), ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("credential/status")]
    public async Task<ActionResult<FanqieCredentialStatus>> GetCredentialStatus(CancellationToken ct)
        => Ok(await _service.GetCredentialStatusAsync(GetUserId(), ct));

    [HttpGet("books")]
    public async Task<ActionResult<IReadOnlyList<FanqieBookSummary>>> ListBooks(CancellationToken ct)
    {
        try
        {
            return Ok(await _service.ListRemoteBooksAsync(GetUserId(), ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<FanqieCategoryItem>>> ListCategories(CancellationToken ct)
    {
        try
        {
            return Ok(await _service.ListCategoriesAsync(GetUserId(), ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("books")]
    public async Task<ActionResult<FanqieBookSummary>> CreateBook(CreateFanqieBookRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.CreateRemoteBookAsync(GetUserId(), request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>探测短故事 API 路径（需已配置番茄凭证）</summary>
    [HttpGet("short-story/probe")]
    public async Task<ActionResult<FanqieShortStoryProbeResult>> ProbeShortStoryPaths(CancellationToken ct)
        => Ok(await _service.ProbeShortStoryPathsAsync(GetUserId(), ct));

    [HttpDelete("tasks/{taskId:guid}")]
    public async Task<IActionResult> CancelTask(Guid taskId)
        => await _service.CancelTaskAsync(GetUserId(), taskId) ? NoContent() : NotFound();

    private Guid GetUserId()
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.Parse(sub!);
    }
}

[ApiController]
[Authorize]
[Route("api/novel/{novelId:guid}/fanqie")]
public sealed class NovelFanqieController : ControllerBase
{
    private readonly IFanqiePublishService _service;

    public NovelFanqieController(IFanqiePublishService service) => _service = service;

    [HttpPost("bind")]
    public async Task<ActionResult<FanqieBookBindingItem>> Bind(Guid novelId, BindFanqieBookRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.BindBookAsync(GetUserId(), novelId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("binding")]
    public async Task<ActionResult<FanqieBookBindingItem?>> GetBinding(Guid novelId)
        => Ok(await _service.GetBindingAsync(GetUserId(), novelId));

    [HttpGet("remote-chapters")]
    public async Task<ActionResult<IReadOnlyList<FanqieChapterRemoteItem>>> SyncRemoteChapters(Guid novelId, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.SyncRemoteChaptersAsync(GetUserId(), novelId, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("publish")]
    public async Task<ActionResult<FanqiePublishBatchResult>> Publish(Guid novelId, FanqiePublishChapterRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.SubmitPublishAsync(GetUserId(), novelId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("tasks")]
    public async Task<ActionResult<IReadOnlyList<FanqiePublishTaskItem>>> ListTasks(Guid novelId)
        => Ok(await _service.ListTasksAsync(GetUserId(), novelId));

    [HttpGet("short-story/remote-stories")]
    public async Task<ActionResult<IReadOnlyList<FanqieShortStorySummary>>> ListRemoteShortStories(CancellationToken ct)
    {
        try
        {
            return Ok(await _service.ListRemoteShortStoriesAsync(GetUserId(), ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("short-story/bind")]
    public async Task<ActionResult<FanqieBookBindingItem>> BindShortStory(
        Guid novelId, BindFanqieShortStoryRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.BindShortStoryAsync(GetUserId(), novelId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("short-story/publish")]
    public async Task<ActionResult<FanqiePublishBatchResult>> PublishShortStory(
        Guid novelId, FanqiePublishShortStoryRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.SubmitShortStoryPublishAsync(GetUserId(), novelId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    private Guid GetUserId()
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.Parse(sub!);
    }
}
