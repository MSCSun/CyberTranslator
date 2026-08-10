using System.Security.Claims;
using System.Text;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using CyberTranslator.Api.Services.Music;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CyberTranslator.Api.Hubs;

[Authorize]
public sealed class MusicHub : Hub
{
    private readonly IMusicLyricsService _lyricsService;
    private readonly IMusicService _musicService;
    private readonly IMusicSkillService _skillService;

    public MusicHub(
        IMusicLyricsService lyricsService,
        IMusicService musicService,
        IMusicSkillService skillService)
    {
        _lyricsService = lyricsService;
        _musicService = musicService;
        _skillService = skillService;
    }

    /// <summary>流式生成歌词。客户端监听 LyricsChunk / LyricsCompleted / LyricsFailed</summary>
    public async Task GenerateLyrics(Guid projectId, Guid trackId, GenerateLyricsRequest request)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty)
        {
            await Clients.Caller.SendAsync("LyricsFailed", new { trackId = trackId.ToString(), message = "未识别到登录用户。" });
            return;
        }

        var project = await _musicService.GetProjectAsync(userId, projectId, Context.ConnectionAborted);
        var track = await _musicService.GetTrackAsync(userId, projectId, trackId, Context.ConnectionAborted);
        if (project is null || track is null)
        {
            await Clients.Caller.SendAsync("LyricsFailed", new { trackId = trackId.ToString(), message = "曲目不存在。" });
            return;
        }

        var skillContent = await _skillService.ResolveSkillContentAsync(userId, project.SkillId, Context.ConnectionAborted);
        var full = new StringBuilder();
        try
        {
            await Clients.Caller.SendAsync("LyricsStarted", new { projectId, trackId }, Context.ConnectionAborted);
            await foreach (var chunk in _lyricsService.StreamLyricsAsync(userId, request, skillContent, Context.ConnectionAborted))
            {
                full.Append(chunk);
                await Clients.Caller.SendAsync(
                    "LyricsChunk",
                    new { projectId, trackId, text = chunk, done = false },
                    Context.ConnectionAborted);
            }

            var lyrics = full.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(lyrics))
            {
                await _musicService.UpdateTrackAsync(
                    userId,
                    projectId,
                    trackId,
                    new UpdateMusicTrackRequest(null, null, lyrics, null),
                    Context.ConnectionAborted);
            }

            await Clients.Caller.SendAsync(
                "LyricsCompleted",
                new { projectId, trackId, lyrics },
                Context.ConnectionAborted);
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync(
                "LyricsFailed",
                new { projectId, trackId, message = ex.Message },
                CancellationToken.None);
        }
    }

    public async Task GenerateStylePrompt(Guid projectId, Guid trackId, string? theme, string? mood, string? genre)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return;

        try
        {
            var project = await _musicService.GetProjectAsync(userId, projectId, Context.ConnectionAborted);
            if (project is null) return;

            var skillContent = await _skillService.ResolveSkillContentAsync(userId, project.SkillId, Context.ConnectionAborted);
            var prompt = await _lyricsService.GenerateStylePromptAsync(
                userId,
                theme ?? project.Title,
                mood ?? project.MoodTags,
                genre ?? project.Genre,
                skillContent,
                Context.ConnectionAborted);
            await _musicService.UpdateTrackAsync(
                userId,
                projectId,
                trackId,
                new UpdateMusicTrackRequest(null, null, null, prompt),
                Context.ConnectionAborted);
            await Clients.Caller.SendAsync(
                "StylePromptCompleted",
                new { projectId, trackId, stylePrompt = prompt },
                Context.ConnectionAborted);
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync(
                "StylePromptFailed",
                new { projectId, trackId, message = ex.Message },
                CancellationToken.None);
        }
    }

    private Guid GetUserId()
    {
        var value = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
    }
}
