using System.Security.Claims;
using System.Text;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using CyberTranslator.Api.Services.Drama;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CyberTranslator.Api.Hubs;

[Authorize]
public sealed class DramaHub : Hub
{
    private readonly IDramaService _dramaService;
    private readonly IDramaScriptService _scriptService;
    private readonly IDramaSkillService _skillService;

    public DramaHub(
        IDramaService dramaService,
        IDramaScriptService scriptService,
        IDramaSkillService skillService)
    {
        _dramaService = dramaService;
        _scriptService = scriptService;
        _skillService = skillService;
    }

    public async Task StreamScriptMarkdown(Guid projectId, Guid episodeId, GenerateDramaScriptRequest request)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty)
        {
            await Clients.Caller.SendAsync("ScriptFailed", new { episodeId, message = "未识别到登录用户。" });
            return;
        }

        var projectDetail = await _dramaService.GetProjectAsync(userId, projectId, Context.ConnectionAborted);
        var episodeDetail = await _dramaService.GetEpisodeAsync(userId, projectId, episodeId, Context.ConnectionAborted);
        if (projectDetail is null || episodeDetail is null)
        {
            await Clients.Caller.SendAsync("ScriptFailed", new { episodeId, message = "剧集不存在。" });
            return;
        }

        var project = new DramaProjectEntity
        {
            Id = projectDetail.Id,
            UserId = userId,
            Title = projectDetail.Title,
            NovelId = projectDetail.NovelId,
            ChapterFromId = projectDetail.ChapterFromId,
            ChapterToId = projectDetail.ChapterToId,
            SkillId = projectDetail.SkillId,
            Description = projectDetail.Description,
            ContextSummary = projectDetail.ContextSummary
        };
        var episode = new DramaEpisodeEntity
        {
            Id = episodeDetail.Id,
            ProjectId = projectId,
            Title = episodeDetail.Title,
            TargetDurationSeconds = episodeDetail.TargetDurationSeconds
        };

        var full = new StringBuilder();
        try
        {
            await Clients.Caller.SendAsync("ScriptStarted", new { projectId, episodeId }, Context.ConnectionAborted);
            await foreach (var chunk in _scriptService.StreamScriptMarkdownAsync(
                userId, project, episode, request.SourceChapterId, request.ExtraHint, Context.ConnectionAborted,
                request.Temperature))
            {
                full.Append(chunk);
                await Clients.Caller.SendAsync(
                    "ScriptChunk",
                    new { projectId, episodeId, text = chunk },
                    Context.ConnectionAborted);
            }

            await Clients.Caller.SendAsync(
                "ScriptCompleted",
                new { projectId, episodeId, markdown = full.ToString().Trim() },
                Context.ConnectionAborted);
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync(
                "ScriptFailed",
                new { projectId, episodeId, message = ex.Message },
                CancellationToken.None);
        }
    }

    private Guid GetUserId()
    {
        var value = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
    }
}
