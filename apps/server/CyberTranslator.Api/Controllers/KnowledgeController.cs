using System.Security.Claims;
using CyberTranslator.Api.Authorization;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/knowledge")]
public sealed class KnowledgeController : ControllerBase
{
    private readonly IKnowledgeService _service;

    public KnowledgeController(IKnowledgeService service) => _service = service;

    [HttpPost("spaces")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeSpaceItem>> CreateSpace(CreateKnowledgeSpaceRequest request, CancellationToken ct)
    {
        try { return Ok(await _service.CreateSpaceAsync(GetUserId(), request, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("spaces")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeSpaceItem>>> ListSpaces(CancellationToken ct) =>
        Ok(await _service.ListSpacesAsync(GetUserId(), ct));

    [HttpPatch("spaces/{spaceId:guid}")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeSpaceItem>> UpdateSpace(
        Guid spaceId, UpdateKnowledgeSpaceRequest request, CancellationToken ct)
    {
        try
        {
            var item = await _service.UpdateSpaceAsync(GetUserId(), spaceId, request, ct);
            return item is null ? NotFound() : Ok(item);
        }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpDelete("spaces/{spaceId:guid}")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<IActionResult> DeleteSpace(Guid spaceId, CancellationToken ct) =>
        await _service.DeleteSpaceAsync(GetUserId(), spaceId, ct) ? NoContent() : NotFound();

    [HttpPost("spaces/{spaceId:guid}/upload")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    [RequestSizeLimit(520_000_000)]
    public async Task<ActionResult<KnowledgeSourceItem>> Upload(
        Guid spaceId, IFormFile file, [FromForm] Guid categoryId, CancellationToken ct)
    {
        try
        {
            if (categoryId == Guid.Empty)
                return BadRequest(new { message = "请选择知识类别。" });
            return Ok(await _service.UploadAsync(GetUserId(), spaceId, file, categoryId, ct));
        }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("spaces/{spaceId:guid}/categories")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeCategoryItem>>> ListCategories(Guid spaceId, CancellationToken ct) =>
        Ok(await _service.ListCategoriesAsync(GetUserId(), spaceId, ct));

    [HttpPost("spaces/{spaceId:guid}/categories")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeCategoryItem>> CreateCategory(
        Guid spaceId, CreateKnowledgeCategoryRequest request, CancellationToken ct)
    {
        try { return Ok(await _service.CreateCategoryAsync(GetUserId(), spaceId, request, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPatch("spaces/{spaceId:guid}/categories/{categoryId:guid}")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeCategoryItem>> UpdateCategory(
        Guid spaceId, Guid categoryId, UpdateKnowledgeCategoryRequest request, CancellationToken ct)
    {
        try
        {
            var item = await _service.UpdateCategoryAsync(GetUserId(), spaceId, categoryId, request, ct);
            return item is null ? NotFound() : Ok(item);
        }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpDelete("spaces/{spaceId:guid}/categories/{categoryId:guid}")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<IActionResult> DeleteCategory(Guid spaceId, Guid categoryId, CancellationToken ct)
    {
        try
        {
            return await _service.DeleteCategoryAsync(GetUserId(), spaceId, categoryId, ct)
                ? NoContent()
                : NotFound();
        }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPatch("sources/{sourceId:guid}/category")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeSourceItem>> UpdateSourceCategory(
        Guid sourceId, UpdateKnowledgeSourceCategoryRequest request, CancellationToken ct)
    {
        try { return Ok(await _service.UpdateSourceCategoryAsync(GetUserId(), sourceId, request, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("sources/url")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeSourceItem>> IngestUrl(KnowledgeUrlIngestRequest request, CancellationToken ct)
    {
        try { return Ok(await _service.IngestUrlAsync(GetUserId(), request, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("spaces/{spaceId:guid}/sources")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeSourceItem>>> ListSources(
        Guid spaceId,
        [FromQuery] string? category = null,
        [FromQuery] string? tag = null,
        CancellationToken ct = default) =>
        Ok(await _service.ListSourcesAsync(GetUserId(), spaceId, category, tag, ct));

    [HttpGet("sources/{sourceId:guid}")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeSourceItem>> GetSource(Guid sourceId, CancellationToken ct)
    {
        var item = await _service.GetSourceAsync(GetUserId(), sourceId, ct);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpGet("sources/{sourceId:guid}/chunks")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeChunkItem>>> ListChunks(Guid sourceId, CancellationToken ct) =>
        Ok(await _service.ListChunksAsync(GetUserId(), sourceId, ct));

    [HttpGet("chunks/{chunkId:guid}/asset")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<IActionResult> GetChunkAsset(Guid chunkId, CancellationToken ct)
    {
        var asset = await _service.OpenChunkAssetAsync(GetUserId(), chunkId, ct);
        if (asset is null) return NotFound();
        return File(asset.Value.Stream, asset.Value.ContentType, asset.Value.FileName);
    }

    [HttpDelete("sources/{sourceId:guid}")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<IActionResult> DeleteSource(Guid sourceId, CancellationToken ct) =>
        await _service.DeleteSourceAsync(GetUserId(), sourceId, ct) ? NoContent() : NotFound();

    [HttpPost("sources/{sourceId:guid}/reindex")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeJobSummary>> Reindex(Guid sourceId, CancellationToken ct)
    {
        try { return Ok(await _service.ReindexSourceAsync(GetUserId(), sourceId, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("jobs")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeJobSummary>>> ListJobs(
        [FromQuery] Guid? spaceId = null, CancellationToken ct = default) =>
        Ok(await _service.ListJobsAsync(GetUserId(), spaceId, ct));

    [HttpPost("search")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeAskResult>> Search(KnowledgeSearchRequest request, CancellationToken ct)
    {
        try { return Ok(await _service.SearchAsync(GetUserId(), request, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("ask")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeAskResult>> Ask(KnowledgeAskRequest request, CancellationToken ct)
    {
        try { return Ok(await _service.AskAsync(GetUserId(), request, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("spaces/{spaceId:guid}/chat-sessions")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeChatSessionItem>>> ListChatSessions(
        Guid spaceId, CancellationToken ct) =>
        Ok(await _service.ListChatSessionsAsync(GetUserId(), spaceId, ct));

    [HttpPost("chat-sessions")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeChatSessionItem>> CreateChatSession(
        CreateKnowledgeChatSessionRequest request, CancellationToken ct)
    {
        try { return Ok(await _service.CreateChatSessionAsync(GetUserId(), request, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPatch("chat-sessions/{sessionId:guid}")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeChatSessionItem>> UpdateChatSession(
        Guid sessionId, UpdateKnowledgeChatSessionRequest request, CancellationToken ct)
    {
        try
        {
            var item = await _service.UpdateChatSessionAsync(GetUserId(), sessionId, request, ct);
            return item is null ? NotFound() : Ok(item);
        }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpDelete("chat-sessions/{sessionId:guid}")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<IActionResult> DeleteChatSession(Guid sessionId, CancellationToken ct) =>
        await _service.DeleteChatSessionAsync(GetUserId(), sessionId, ct) ? NoContent() : NotFound();

    [HttpGet("chat-sessions/{sessionId:guid}/messages")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeChatMessageItem>>> ListChatMessages(
        Guid sessionId, CancellationToken ct)
    {
        try { return Ok(await _service.ListChatMessagesAsync(GetUserId(), sessionId, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("export-brief")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<IActionResult> ExportBrief(KnowledgeExportBriefRequest request, CancellationToken ct)
    {
        try
        {
            var (bytes, fileName) = await _service.ExportBriefAsync(GetUserId(), request, ct);
            return File(bytes, "application/zip", fileName);
        }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("crawl-sites")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeCrawlSiteItem>> CreateCrawlSite(
        CreateKnowledgeCrawlSiteRequest request, CancellationToken ct)
    {
        try { return Ok(await _service.CreateCrawlSiteAsync(GetUserId(), request, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("spaces/{spaceId:guid}/crawl-sites")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeCrawlSiteItem>>> ListCrawlSites(Guid spaceId, CancellationToken ct) =>
        Ok(await _service.ListCrawlSitesAsync(GetUserId(), spaceId, ct));

    [HttpPost("crawl-sites/run")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeJobSummary>> RunCrawl(RunKnowledgeCrawlRequest request, CancellationToken ct)
    {
        try { return Ok(await _service.RunCrawlAsync(GetUserId(), request, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("ontology-templates")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeOntologyItem>>> ListOntologyTemplates() =>
        Ok(await _service.ListOntologyTemplatesAsync());

    [HttpGet("spaces/{spaceId:guid}/ontology")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeOntologyItem>> GetOntology(Guid spaceId, CancellationToken ct)
    {
        try { return Ok(await _service.GetOntologyAsync(GetUserId(), spaceId, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("sources/{sourceId:guid}/extract")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeExtractJobSummary>> Extract(Guid sourceId, CancellationToken ct)
    {
        try { return Ok(await _service.EnqueueGraphExtractAsync(GetUserId(), sourceId, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("spaces/{spaceId:guid}/entities")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeEntityItem>>> ListEntities(
        Guid spaceId,
        [FromQuery] string? q = null,
        [FromQuery] string? type = null,
        CancellationToken ct = default)
    {
        try { return Ok(await _service.ListEntitiesAsync(GetUserId(), spaceId, q, type, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("entities/{entityId:guid}/neighbors")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeNeighborItem>>> ListNeighbors(Guid entityId, CancellationToken ct)
    {
        try { return Ok(await _service.ListNeighborsAsync(GetUserId(), entityId, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("spaces/{spaceId:guid}/graph")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeGraphView>> GetSpaceGraph(
        Guid spaceId,
        [FromQuery] string? q = null,
        [FromQuery] string? type = null,
        [FromQuery] int? limit = null,
        CancellationToken ct = default)
    {
        try { return Ok(await _service.GetSpaceGraphAsync(GetUserId(), spaceId, q, type, limit, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("graph/status")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeGraphStatusItem>> GraphStatus(CancellationToken ct) =>
        Ok(await _service.GetGraphStatusAsync(ct));

    [HttpPost("spaces/{spaceId:guid}/graph/sync-neo4j")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeGraphSyncResult>> SyncNeo4j(Guid spaceId, CancellationToken ct)
    {
        try { return Ok(await _service.SyncSpaceGraphToNeo4jAsync(GetUserId(), spaceId, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("qdrant/status")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeQdrantStatusItem>> QdrantStatus(CancellationToken ct) =>
        Ok(await _service.GetQdrantStatusAsync(ct));

    [HttpGet("spaces/{spaceId:guid}/qdrant/summary")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<KnowledgeQdrantSpaceSummary>> QdrantSummary(Guid spaceId, CancellationToken ct)
    {
        try { return Ok(await _service.GetQdrantSpaceSummaryAsync(GetUserId(), spaceId, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("spaces/{spaceId:guid}/qdrant/points")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeQdrantPointItem>>> QdrantPoints(
        Guid spaceId,
        [FromQuery] Guid? sourceId = null,
        [FromQuery] int? limit = null,
        CancellationToken ct = default)
    {
        try { return Ok(await _service.ListQdrantPointsAsync(GetUserId(), spaceId, sourceId, limit, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("spaces/{spaceId:guid}/qdrant/search")]
    [RequirePermission(RbacPermissions.KnowledgeUse)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeQdrantSearchHit>>> QdrantSearch(
        Guid spaceId, KnowledgeQdrantSearchRequest request, CancellationToken ct)
    {
        try { return Ok(await _service.DebugQdrantSearchAsync(GetUserId(), spaceId, request, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    private Guid GetUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(claim, out var userId))
            throw new UnauthorizedAccessException();
        return userId;
    }
}
