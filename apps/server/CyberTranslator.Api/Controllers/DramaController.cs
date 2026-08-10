using CyberTranslator.Core.Models;
using System.Security.Claims;
using CyberTranslator.Api.Authorization;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using CyberTranslator.Api.Services.Drama;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/drama")]
public sealed class DramaController : ControllerBase
{
    private readonly IDramaService _service;
    private readonly IDramaScriptService _scriptService;

    public DramaController(IDramaService service, IDramaScriptService scriptService)
    {
        _service = service;
        _scriptService = scriptService;
    }

    [HttpPost("projects")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaProjectDetail>> CreateProject(CreateDramaProjectRequest request, CancellationToken ct)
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
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<PagedResult<DramaProjectSummary>>> ListProjects(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var items = await _service.ListProjectsAsync(GetUserId(), page, pageSize, ct);
        return Ok(new PagedResult<DramaProjectSummary>(items, items.Count, page, pageSize));
    }

    [HttpGet("projects/{projectId:guid}")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaProjectDetail>> GetProject(Guid projectId, CancellationToken ct)
    {
        var project = await _service.GetProjectAsync(GetUserId(), projectId, ct);
        return project is null ? NotFound() : Ok(project);
    }

    [HttpPatch("projects/{projectId:guid}")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaProjectDetail>> UpdateProject(
        Guid projectId, UpdateDramaProjectRequest request, CancellationToken ct)
    {
        var project = await _service.UpdateProjectAsync(GetUserId(), projectId, request, ct);
        return project is null ? NotFound() : Ok(project);
    }

    [HttpDelete("projects/{projectId:guid}")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<IActionResult> DeleteProject(Guid projectId, CancellationToken ct) =>
        await _service.DeleteProjectAsync(GetUserId(), projectId, ct) ? NoContent() : NotFound();

    [HttpPost("projects/{projectId:guid}/episodes")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaEpisodeDetail>> CreateEpisode(
        Guid projectId, CreateDramaEpisodeRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.CreateEpisodeAsync(GetUserId(), projectId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("projects/{projectId:guid}/episodes/{episodeId:guid}")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaEpisodeDetail>> GetEpisode(
        Guid projectId, Guid episodeId, CancellationToken ct)
    {
        var episode = await _service.GetEpisodeAsync(GetUserId(), projectId, episodeId, ct);
        return episode is null ? NotFound() : Ok(episode);
    }

    [HttpPatch("projects/{projectId:guid}/episodes/{episodeId:guid}")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaEpisodeDetail>> UpdateEpisode(
        Guid projectId, Guid episodeId, UpdateDramaEpisodeRequest request, CancellationToken ct)
    {
        var episode = await _service.UpdateEpisodeAsync(GetUserId(), projectId, episodeId, request, ct);
        return episode is null ? NotFound() : Ok(episode);
    }

    [HttpDelete("projects/{projectId:guid}/episodes/{episodeId:guid}")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<IActionResult> DeleteEpisode(Guid projectId, Guid episodeId, CancellationToken ct) =>
        await _service.DeleteEpisodeAsync(GetUserId(), projectId, episodeId, ct) ? NoContent() : NotFound();

    [HttpPost("projects/{projectId:guid}/episodes/{episodeId:guid}/generate-script")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaGenerationJobSummary>> GenerateScript(
        Guid projectId, Guid episodeId, GenerateDramaScriptRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.QueueScriptGenerationAsync(GetUserId(), projectId, episodeId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("projects/{projectId:guid}/episodes/{episodeId:guid}/generate-storyboard")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaGenerationJobSummary>> GenerateStoryboard(
        Guid projectId, Guid episodeId, GenerateDramaStoryboardRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.QueueStoryboardGenerationAsync(GetUserId(), projectId, episodeId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("projects/{projectId:guid}/episodes/{episodeId:guid}/generate-characters")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaGenerationJobSummary>> GenerateCharacters(
        Guid projectId, Guid episodeId, GenerateDramaCharactersRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.QueueCharacterSheetAsync(GetUserId(), projectId, episodeId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("projects/{projectId:guid}/episodes/{episodeId:guid}/generate-character-portraits")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaGenerationJobSummary>> GenerateCharacterPortraits(
        Guid projectId, Guid episodeId, GenerateDramaCharacterPortraitsRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.QueueCharacterPortraitsAsync(GetUserId(), projectId, episodeId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("projects/{projectId:guid}/episodes/{episodeId:guid}/generate-keyframes")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaGenerationJobSummary>> GenerateKeyframes(
        Guid projectId, Guid episodeId, GenerateDramaKeyframesRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.QueueKeyframesAsync(GetUserId(), projectId, episodeId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("projects/{projectId:guid}/episodes/{episodeId:guid}/generate-motion")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaGenerationJobSummary>> GenerateMotion(
        Guid projectId, Guid episodeId, GenerateDramaMotionRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.QueueMotionAsync(GetUserId(), projectId, episodeId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("projects/{projectId:guid}/episodes/{episodeId:guid}/render")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaGenerationJobSummary>> Render(
        Guid projectId, Guid episodeId, RenderDramaEpisodeRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.QueueRenderAsync(GetUserId(), projectId, episodeId, request, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("projects/{projectId:guid}/episodes/{episodeId:guid}/video")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<IActionResult> DownloadVideo(Guid projectId, Guid episodeId, CancellationToken ct)
    {
        var result = await _service.OpenVideoAsync(GetUserId(), projectId, episodeId, ct);
        if (result is null) return NotFound();
        return File(result.Value.Stream, result.Value.ContentType, result.Value.FileName, enableRangeProcessing: true);
    }

    [HttpGet("projects/{projectId:guid}/episodes/{episodeId:guid}/assets")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<IActionResult> DownloadAsset(
        Guid projectId, Guid episodeId, [FromQuery] string path, CancellationToken ct)
    {
        var result = await _service.OpenAssetAsync(GetUserId(), projectId, episodeId, path, ct);
        if (result is null) return NotFound();
        return File(result.Value.Stream, result.Value.ContentType, result.Value.FileName);
    }

    [HttpDelete("projects/{projectId:guid}/episodes/{episodeId:guid}/assets")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaEpisodeDetail>> DeleteAsset(
        Guid projectId, Guid episodeId, [FromQuery] string path, CancellationToken ct)
    {
        try
        {
            var episode = await _service.DeleteEpisodeAssetAsync(GetUserId(), projectId, episodeId, path, ct);
            return episode is null ? NotFound() : Ok(episode);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("projects/{projectId:guid}/episodes/{episodeId:guid}/video")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaEpisodeDetail>> ClearVideo(
        Guid projectId, Guid episodeId, CancellationToken ct)
    {
        var episode = await _service.ClearEpisodeVideoAsync(GetUserId(), projectId, episodeId, ct);
        return episode is null ? NotFound() : Ok(episode);
    }

    [HttpGet("projects/{projectId:guid}/episodes/{episodeId:guid}/export-markdown")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<object>> ExportMarkdown(Guid projectId, Guid episodeId, CancellationToken ct)
    {
        var md = await _service.ExportScriptMarkdownAsync(GetUserId(), projectId, episodeId, ct);
        if (md is null) return NotFound(new { message = "暂无剧本。" });
        return Ok(new { markdown = md });
    }

    /// <summary>素材库清单：各镜是否已有关键帧/动态/TTS/SFX。</summary>
    [HttpGet("projects/{projectId:guid}/episodes/{episodeId:guid}/materials")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<ActionResult<DramaMaterialManifest>> GetMaterials(
        Guid projectId, Guid episodeId, CancellationToken ct)
    {
        var manifest = await _service.GetMaterialsManifestAsync(GetUserId(), projectId, episodeId, ct);
        return manifest is null ? NotFound() : Ok(manifest);
    }

    /// <summary>下载素材 ZIP。不传 shotIndex=整集；传镜号=单镜包（含视频+音频+元数据）。</summary>
    [HttpGet("projects/{projectId:guid}/episodes/{episodeId:guid}/export-materials")]
    [RequirePermission(RbacPermissions.DramaUse)]
    public async Task<IActionResult> ExportMaterials(
        Guid projectId, Guid episodeId, [FromQuery] int? shotIndex, CancellationToken ct)
    {
        try
        {
            var result = await _service.OpenMaterialsZipAsync(GetUserId(), projectId, episodeId, shotIndex, ct);
            if (result is null) return NotFound();
            return File(result.Value.Stream, "application/zip", result.Value.FileName);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("providers")]
    [RequirePermission(RbacPermissions.DramaProvidersRead)]
    public async Task<ActionResult<IReadOnlyList<DramaProviderItem>>> ListProviders(CancellationToken ct) =>
        Ok(await _service.ListProvidersAsync(GetUserId(), ct));

    [HttpPost("providers")]
    [RequirePermission(RbacPermissions.DramaProvidersWrite)]
    public async Task<ActionResult<DramaProviderItem>> CreateProvider(
        UpsertDramaProviderRequest request, CancellationToken ct) =>
        Ok(await _service.UpsertProviderAsync(GetUserId(), null, request, ct));

    [HttpPut("providers/{providerId:guid}")]
    [RequirePermission(RbacPermissions.DramaProvidersWrite)]
    public async Task<ActionResult<DramaProviderItem>> UpdateProvider(
        Guid providerId, UpsertDramaProviderRequest request, CancellationToken ct) =>
        Ok(await _service.UpsertProviderAsync(GetUserId(), providerId, request, ct));

    [HttpDelete("providers/{providerId:guid}")]
    [RequirePermission(RbacPermissions.DramaProvidersWrite)]
    public async Task<IActionResult> DeleteProvider(Guid providerId, CancellationToken ct) =>
        await _service.DeleteProviderAsync(GetUserId(), providerId, ct) ? NoContent() : NotFound();

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
    }
}
