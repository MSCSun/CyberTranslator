using System.Security.Claims;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services.Qimao;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/qimao")]
public sealed class QimaoController : ControllerBase
{
    private readonly IQimaoPublishService _service;

    public QimaoController(IQimaoPublishService service) => _service = service;

    [HttpPut("credential")]
    public async Task<IActionResult> SaveCredential(SaveQimaoCredentialRequest request, CancellationToken ct)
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
    public async Task<ActionResult<QimaoCredentialStatus>> GetCredentialStatus(CancellationToken ct)
        => Ok(await _service.GetCredentialStatusAsync(GetUserId(), ct));

    [HttpGet("books")]
    public async Task<ActionResult<IReadOnlyList<QimaoBookSummary>>> ListBooks(CancellationToken ct)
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
    public async Task<ActionResult<IReadOnlyList<QimaoCategoryItem>>> ListCategories(CancellationToken ct)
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
    public async Task<ActionResult<QimaoBookSummary>> CreateBook(CreateQimaoBookRequest request, CancellationToken ct)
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

    [HttpGet("probe")]
    public async Task<ActionResult<QimaoPathProbeResult>> ProbePaths(CancellationToken ct)
        => Ok(await _service.ProbePathsAsync(GetUserId(), ct));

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
[Route("api/novel/{novelId:guid}/qimao")]
public sealed class NovelQimaoController : ControllerBase
{
    private readonly IQimaoPublishService _service;

    public NovelQimaoController(IQimaoPublishService service) => _service = service;

    [HttpPost("bind-manual")]
    public async Task<ActionResult<QimaoBookBindingItem>> BindManual(Guid novelId, BindQimaoBookManualRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.BindBookManualAsync(GetUserId(), novelId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("bind")]
    public async Task<ActionResult<QimaoBookBindingItem>> Bind(Guid novelId, BindQimaoBookRequest request, CancellationToken ct)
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
    public async Task<ActionResult<QimaoBookBindingItem?>> GetBinding(Guid novelId)
        => Ok(await _service.GetBindingAsync(GetUserId(), novelId));

    [HttpGet("remote-chapters")]
    public async Task<ActionResult<IReadOnlyList<QimaoChapterRemoteItem>>> SyncRemoteChapters(Guid novelId, CancellationToken ct)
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
    public async Task<ActionResult<QimaoPublishBatchResult>> Publish(Guid novelId, QimaoPublishChapterRequest request, CancellationToken ct)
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
    public async Task<ActionResult<IReadOnlyList<QimaoPublishTaskItem>>> ListTasks(Guid novelId)
        => Ok(await _service.ListTasksAsync(GetUserId(), novelId));

    [HttpGet("short-story/remote-stories")]
    public async Task<ActionResult<IReadOnlyList<QimaoShortStorySummary>>> ListRemoteShortStories(CancellationToken ct)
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
    public async Task<ActionResult<QimaoBookBindingItem>> BindShortStory(
        Guid novelId, BindQimaoShortStoryRequest request, CancellationToken ct)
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

    [HttpPost("browser-publish-payload")]
    public async Task<ActionResult<QimaoBrowserPublishPayload>> BuildBrowserPublishPayload(
        Guid novelId, QimaoBrowserPublishPayloadRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.BuildBrowserPublishPayloadAsync(GetUserId(), novelId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("browser-publish-export")]
    public async Task<ActionResult<QimaoBrowserPublishExportResult>> ExportBrowserPublish(
        Guid novelId, QimaoBrowserPublishPayloadRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.ExportBrowserPublishAsync(GetUserId(), novelId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("short-story/publish")]
    public async Task<ActionResult<QimaoPublishBatchResult>> PublishShortStory(
        Guid novelId, QimaoPublishShortStoryRequest request, CancellationToken ct)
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
