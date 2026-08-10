using CyberTranslator.Core.Models;
using System.Security.Claims;
using CyberTranslator.Api.Authorization;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using CyberTranslator.Api.Services.Music;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/music")]
public sealed class MusicController : ControllerBase
{
    private readonly IMusicService _musicService;
    private readonly IMusicLyricsService _lyricsService;
    private readonly IMusicLrcService _lrcService;
    private readonly IMusicSkillService _skillService;

    public MusicController(
        IMusicService musicService,
        IMusicLyricsService lyricsService,
        IMusicLrcService lrcService,
        IMusicSkillService skillService)
    {
        _musicService = musicService;
        _lyricsService = lyricsService;
        _lrcService = lrcService;
        _skillService = skillService;
    }

    [HttpPost("projects/generate-idea")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<GeneratedMusicProjectIdea>> GenerateProjectIdea(
        GenerateMusicProjectIdeaRequest request,
        CancellationToken ct)
    {
        try
        {
            var skillId = await _skillService.ResolveProjectSkillIdAsync(GetUserId(), request.SkillId, ct);
            var skillContent = await _skillService.ResolveSkillContentAsync(GetUserId(), skillId, ct);
            var idea = await _lyricsService.GenerateProjectIdeaAsync(GetUserId(), request, skillContent, ct);
            return Ok(idea);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("projects")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<MusicProjectDetail>> CreateProject(
        CreateMusicProjectRequest request,
        CancellationToken ct)
    {
        var result = await _musicService.CreateProjectAsync(GetUserId(), request, ct);
        return Ok(result);
    }

    [HttpGet("projects")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<PagedResult<MusicProjectSummary>>> ListProjects(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var items = await _musicService.ListProjectsAsync(GetUserId(), page, pageSize, ct);
        return Ok(new PagedResult<MusicProjectSummary>(items, items.Count, page, pageSize));
    }

    [HttpGet("projects/{projectId:guid}")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<MusicProjectDetail>> GetProject(Guid projectId, CancellationToken ct)
    {
        var project = await _musicService.GetProjectAsync(GetUserId(), projectId, ct);
        return project is null ? NotFound() : Ok(project);
    }

    [HttpPatch("projects/{projectId:guid}")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<MusicProjectDetail>> UpdateProject(
        Guid projectId,
        UpdateMusicProjectRequest request,
        CancellationToken ct)
    {
        var project = await _musicService.UpdateProjectAsync(GetUserId(), projectId, request, ct);
        return project is null ? NotFound() : Ok(project);
    }

    [HttpDelete("projects/{projectId:guid}")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<IActionResult> DeleteProject(Guid projectId, CancellationToken ct)
    {
        return await _musicService.DeleteProjectAsync(GetUserId(), projectId, ct) ? NoContent() : NotFound();
    }

    [HttpPost("projects/{projectId:guid}/tracks")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<MusicTrackDetail>> CreateTrack(
        Guid projectId,
        CreateMusicTrackRequest request,
        CancellationToken ct)
    {
        try
        {
            var track = await _musicService.CreateTrackAsync(GetUserId(), projectId, request, ct);
            return Ok(track);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("projects/{projectId:guid}/tracks/{trackId:guid}")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<MusicTrackDetail>> GetTrack(
        Guid projectId,
        Guid trackId,
        CancellationToken ct)
    {
        var track = await _musicService.GetTrackAsync(GetUserId(), projectId, trackId, ct);
        return track is null ? NotFound() : Ok(track);
    }

    [HttpPatch("projects/{projectId:guid}/tracks/{trackId:guid}")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<MusicTrackDetail>> UpdateTrack(
        Guid projectId,
        Guid trackId,
        UpdateMusicTrackRequest request,
        CancellationToken ct)
    {
        var track = await _musicService.UpdateTrackAsync(GetUserId(), projectId, trackId, request, ct);
        return track is null ? NotFound() : Ok(track);
    }

    [HttpDelete("projects/{projectId:guid}/tracks/{trackId:guid}")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<IActionResult> DeleteTrack(Guid projectId, Guid trackId, CancellationToken ct)
    {
        return await _musicService.DeleteTrackAsync(GetUserId(), projectId, trackId, ct) ? NoContent() : NotFound();
    }

    [HttpPost("projects/{projectId:guid}/tracks/{trackId:guid}/generate")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<MusicGenerationJobSummary>> GenerateTrack(
        Guid projectId,
        Guid trackId,
        GenerateMusicTrackRequest request,
        CancellationToken ct)
    {
        try
        {
            var job = await _musicService.StartGenerationAsync(GetUserId(), projectId, trackId, request, ct);
            return Ok(job);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (TaskCanceledException)
        {
            return StatusCode(504, new { message = "音乐生成请求超时，请稍后重试。" });
        }
    }

    [HttpPost("projects/{projectId:guid}/tracks/{trackId:guid}/generate-lyrics")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<object>> GenerateLyrics(
        Guid projectId,
        Guid trackId,
        GenerateLyricsRequest request,
        CancellationToken ct)
    {
        var userId = GetUserId();
        var project = await _musicService.GetProjectAsync(userId, projectId, ct);
        var track = await _musicService.GetTrackAsync(userId, projectId, trackId, ct);
        if (project is null || track is null) return NotFound();

        try
        {
            var skillContent = await _skillService.ResolveSkillContentAsync(userId, project.SkillId, ct);
            var sb = new System.Text.StringBuilder();
            await foreach (var chunk in _lyricsService.StreamLyricsAsync(userId, request, skillContent, ct))
            {
                sb.Append(chunk);
            }

            var lyrics = sb.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(lyrics))
            {
                await _musicService.UpdateTrackAsync(
                    userId,
                    projectId,
                    trackId,
                    new UpdateMusicTrackRequest(null, null, lyrics, null),
                    ct);
            }

            return Ok(new { lyrics });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("projects/{projectId:guid}/tracks/{trackId:guid}/generate-lrc")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<GenerateMusicLrcResponse>> GenerateLrc(
        Guid projectId,
        Guid trackId,
        CancellationToken ct)
    {
        try
        {
            var result = await _lrcService.GenerateAsync(GetUserId(), projectId, trackId, ct);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("projects/{projectId:guid}/tracks/{trackId:guid}/generate-style-prompt")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<object>> GenerateStylePrompt(
        Guid projectId,
        Guid trackId,
        CancellationToken ct)
    {
        var userId = GetUserId();
        var project = await _musicService.GetProjectAsync(userId, projectId, ct);
        var track = await _musicService.GetTrackAsync(userId, projectId, trackId, ct);
        if (project is null || track is null) return NotFound();

        try
        {
            var skillContent = await _skillService.ResolveSkillContentAsync(userId, project.SkillId, ct);
            var prompt = await _lyricsService.GenerateStylePromptAsync(
                userId,
                project.Title,
                project.MoodTags,
                project.Genre,
                skillContent,
                ct);
            await _musicService.UpdateTrackAsync(
                userId,
                projectId,
                trackId,
                new UpdateMusicTrackRequest(null, null, null, prompt),
                ct);
            return Ok(new { stylePrompt = prompt });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("projects/{projectId:guid}/tracks/{trackId:guid}/suno-defaults")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<MusicSunoDefaultsResponse>> GetSunoDefaults(
        Guid projectId,
        Guid trackId,
        CancellationToken ct)
    {
        try
        {
            return Ok(await _musicService.GetSunoDefaultsAsync(GetUserId(), projectId, trackId, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("projects/{projectId:guid}/tracks/{trackId:guid}/trim")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<MusicTrackDetail>> TrimTrack(
        Guid projectId,
        Guid trackId,
        TrimMusicTrackRequest request,
        CancellationToken ct)
    {
        try
        {
            var track = await _musicService.TrimTrackAsync(GetUserId(), projectId, trackId, request, ct);
            return track is null ? NotFound() : Ok(track);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("projects/{projectId:guid}/tracks/{trackId:guid}/audio")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<IActionResult> DownloadAudio(Guid projectId, Guid trackId, CancellationToken ct)
    {
        var open = await _musicService.OpenAudioAsync(GetUserId(), projectId, trackId, ct);
        if (open is null) return NotFound();
        return File(open.Value.Stream, open.Value.ContentType, open.Value.FileName);
    }

    [HttpGet("jobs/{jobId:guid}")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<MusicGenerationJobSummary>> GetJob(Guid jobId, CancellationToken ct)
    {
        var job = await _musicService.GetJobAsync(GetUserId(), jobId, ct);
        return job is null ? NotFound() : Ok(job);
    }

    [HttpPost("jobs/{jobId:guid}/cancel")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<IActionResult> CancelJob(Guid jobId, CancellationToken ct)
    {
        return await _musicService.CancelJobAsync(GetUserId(), jobId, ct) ? NoContent() : NotFound();
    }

    [HttpPost("projects/{projectId:guid}/from-novel/{novelId:guid}/chapters/{chapterId:guid}")]
    [RequirePermission(RbacPermissions.MusicUse)]
    public async Task<ActionResult<MusicTrackDetail>> GenerateFromNovelChapter(
        Guid projectId,
        Guid novelId,
        Guid chapterId,
        CancellationToken ct)
    {
        try
        {
            var track = await _musicService.GenerateFromNovelChapterAsync(
                GetUserId(), projectId, novelId, chapterId, ct);
            return track is null ? NotFound() : Ok(track);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("providers")]
    [RequirePermission(RbacPermissions.MusicProvidersRead)]
    public async Task<ActionResult<IReadOnlyList<MusicProviderItem>>> ListProviders(CancellationToken ct)
    {
        return Ok(await _musicService.ListProvidersAsync(GetUserId(), ct));
    }

    [HttpPost("providers")]
    [RequirePermission(RbacPermissions.MusicProvidersWrite)]
    public async Task<ActionResult<MusicProviderItem>> CreateProvider(
        UpsertMusicProviderRequest request,
        CancellationToken ct)
    {
        var item = await _musicService.UpsertProviderAsync(GetUserId(), null, request, ct);
        return Ok(item);
    }

    [HttpPut("providers/{providerId:guid}")]
    [RequirePermission(RbacPermissions.MusicProvidersWrite)]
    public async Task<ActionResult<MusicProviderItem>> UpdateProvider(
        Guid providerId,
        UpsertMusicProviderRequest request,
        CancellationToken ct)
    {
        var item = await _musicService.UpsertProviderAsync(GetUserId(), providerId, request, ct);
        return Ok(item);
    }

    [HttpDelete("providers/{providerId:guid}")]
    [RequirePermission(RbacPermissions.MusicProvidersWrite)]
    public async Task<IActionResult> DeleteProvider(Guid providerId, CancellationToken ct)
    {
        return await _musicService.DeleteProviderAsync(GetUserId(), providerId, ct) ? NoContent() : NotFound();
    }

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
    }
}
