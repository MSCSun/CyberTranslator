using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services.ShortStoryBatch;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/short-story/batch")]
public sealed class ShortStoryBatchController : ControllerBase
{
    private readonly IShortStoryBatchService _service;

    public ShortStoryBatchController(IShortStoryBatchService service) => _service = service;

    [HttpPost]
    public async Task<ActionResult<ShortStoryBatchDetail>> Create(
        CreateShortStoryBatchRequest request, CancellationToken ct)
        => Ok(await _service.CreateBatchAsync(GetUserId(), request, ct));

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ShortStoryBatchSummary>>> List(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await _service.ListBatchesAsync(GetUserId(), page, pageSize, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ShortStoryBatchDetail>> Get(Guid id, CancellationToken ct)
    {
        var detail = await _service.GetBatchAsync(GetUserId(), id, ct);
        return detail is null ? NotFound() : Ok(detail);
    }

    [HttpGet("{id:guid}/items")]
    public async Task<ActionResult<IReadOnlyList<ShortStoryBatchItemDto>>> ListItems(Guid id, CancellationToken ct)
        => Ok(await _service.ListItemsAsync(GetUserId(), id, ct));

    [HttpPost("{id:guid}/start")]
    public async Task<IActionResult> Start(Guid id, CancellationToken ct)
    {
        await _service.StartBatchAsync(GetUserId(), id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/pause")]
    public async Task<IActionResult> Pause(Guid id, CancellationToken ct)
    {
        await _service.PauseBatchAsync(GetUserId(), id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/retry-failed")]
    public async Task<IActionResult> RetryFailed(Guid id, CancellationToken ct)
    {
        try
        {
            await _service.RetryFailedAsync(GetUserId(), id, ct);
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/items/{itemId:guid}/retry")]
    public async Task<IActionResult> RetryItem(Guid id, Guid itemId, CancellationToken ct)
    {
        try
        {
            await _service.RetryItemAsync(GetUserId(), id, itemId, ct);
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("import-topics")]
    public ActionResult<ImportShortStoryTopicsResult> ImportTopics([FromBody] string csvText)
        => Ok(_service.ParseTopicsCsv(csvText));

    [HttpPost("export-topics")]
    public ActionResult<ExportShortStoryTopicsCsvResult> ExportTopics(ExportShortStoryTopicsCsvRequest request)
        => Ok(_service.SerializeTopicsCsv(request.Items));

    [HttpPost("suggest-topics")]
    public async Task<ActionResult<SuggestShortStoryTopicsResult>> SuggestTopics(
        SuggestShortStoryTopicsRequest request, CancellationToken ct)
        => Ok(await _service.SuggestTopicsAsync(GetUserId(), request, ct));

    [HttpPost("suggest-topics/stream")]
    public async Task StreamSuggestTopics(SuggestShortStoryTopicsRequest request, CancellationToken ct)
    {
        Response.ContentType = "text/plain; charset=utf-8";
        Response.Headers.CacheControl = "no-cache";
        await foreach (var chunk in _service.StreamSuggestTopicsAsync(GetUserId(), request, ct))
        {
            await Response.WriteAsync(chunk, ct);
            await Response.Body.FlushAsync(ct);
        }
    }

    [HttpPost("{id:guid}/publish-campaign")]
    public async Task<ActionResult<BatchCampaignPublishResult>> PublishCampaign(
        Guid id, BatchCampaignPublishRequest request, CancellationToken ct)
        => Ok(await _service.PublishCampaignAsync(GetUserId(), id, request, ct));

    private Guid GetUserId() => Guid.Parse(User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value!);
}
