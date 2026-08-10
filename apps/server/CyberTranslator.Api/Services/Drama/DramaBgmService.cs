using CyberTranslator.Infrastructure.Abstractions;
using System.Text;
using System.Text.RegularExpressions;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Api.Services.Music;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Drama;

/// <summary>与音乐模块联动：手动指定或按剧本情绪自动匹配 BGM。</summary>
public interface IDramaBgmService
{
    Task<string?> ResolveBgmPathAsync(Guid userId, Guid? musicProjectId, CancellationToken ct);

    /// <summary>
    /// 按剧本 synopsis / 镜头 sfx / 旁白关键词，从用户音乐库自动挑选最贴合的成曲。
    /// preferredProjectId 非空时优先用该项目。
    /// </summary>
    Task<(Guid? ProjectId, string? AudioPath, string? MatchReason)> AutoMatchAsync(
        Guid userId,
        DramaScriptDocument? script,
        Guid? preferredProjectId,
        CancellationToken ct);
}

public sealed class DramaBgmService : IDramaBgmService
{
    private readonly IMusicStore _store;
    private readonly MusicOptions _options;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<DramaBgmService> _logger;

    public DramaBgmService(
        IMusicStore store,
        IOptions<MusicOptions> options,
        IWebHostEnvironment environment,
        ILogger<DramaBgmService> logger)
    {
        _store = store;
        _options = options.Value;
        _environment = environment;
        _logger = logger;
    }

    public async Task<string?> ResolveBgmPathAsync(Guid userId, Guid? musicProjectId, CancellationToken ct)
    {
        var (_, path, _) = await AutoMatchAsync(userId, null, musicProjectId, ct);
        return path;
    }

    public async Task<(Guid? ProjectId, string? AudioPath, string? MatchReason)> AutoMatchAsync(
        Guid userId,
        DramaScriptDocument? script,
        Guid? preferredProjectId,
        CancellationToken ct)
    {
        if (preferredProjectId.HasValue)
        {
            var preferred = await ResolveProjectTrackAsync(userId, preferredProjectId.Value);
            if (preferred.path is not null)
                return (preferredProjectId, preferred.path, "用户指定音乐项目");
        }

        var projects = await _store.ListProjectsAsync(userId, 1, 80);
        var scored = new List<(Guid Id, string Title, int Score, string Reason, string Path)>();

        var moodTokens = ExtractMoodTokens(script);

        foreach (var p in projects)
        {
            var track = await ResolveProjectTrackAsync(userId, p.Id);
            if (track.path is null) continue;

            var hay = $"{p.Title}|{p.Genre}|{p.MoodTags}|{p.Description}".ToLowerInvariant();
            var score = 0;
            var reasons = new List<string>();

            foreach (var (token, weight) in moodTokens)
            {
                if (hay.Contains(token, StringComparison.OrdinalIgnoreCase))
                {
                    score += weight;
                    reasons.Add(token);
                }
            }

            // 氛围 / 悬疑类标题加权
            if (Regex.IsMatch(hay, "氛围|悬疑|恐怖|紧张|暗黑|阴|惊悚|ambient|dark|suspense|horror|宇宙|空灵"))
            {
                score += 5;
                reasons.Add("氛围向");
            }

            // 电子舞曲 / 流行对惊悚剧本强降权
            if (moodTokens.Any(t => t.Token is "恐怖" or "悬疑" or "紧张" or "阴森")
                && Regex.IsMatch(hay, "温暖|恋爱|甜蜜|儿歌|治愈|轻松|欢快|嘻哈|摇滚|电波|舞曲|dance|pop|嘻哈"))
            {
                score -= 12;
            }

            // 无强情绪匹配时，暗色氛围优先于流行
            if (moodTokens.Any(t => t.Token is "恐怖" or "悬疑")
                && Regex.IsMatch(hay, "氛围|暗|悬|空灵|ambient"))
            {
                score += 4;
            }

            if (score <= 0) score = 1; // 保底可选
            scored.Add((p.Id, p.Title, score, reasons.Count > 0 ? string.Join(",", reasons.Distinct()) : "默认可用", track.path));
        }

        if (scored.Count == 0)
        {
            _logger.LogWarning("自动匹配 BGM：用户 {UserId} 无可用成曲", userId);
            return (null, null, null);
        }

        var best = scored.OrderByDescending(x => x.Score).ThenBy(x => x.Title).First();
        _logger.LogInformation(
            "自动匹配 BGM: {Title} score={Score} reason={Reason}",
            best.Title, best.Score, best.Reason);
        return (best.Id, best.Path, best.Reason);
    }

    private async Task<(string? path, string? title)> ResolveProjectTrackAsync(Guid userId, Guid projectId)
    {
        var project = await _store.FindProjectAsync(userId, projectId);
        if (project is null) return (null, null);

        var tracks = await _store.ListTracksAsync(projectId);
        var track = tracks
            .Where(t => !string.IsNullOrWhiteSpace(t.AudioPath))
            .OrderByDescending(t => t.UpdatedAt ?? t.CreatedAt)
            .FirstOrDefault();
        if (track?.AudioPath is null) return (null, project.Title);

        var full = ResolveMusicPath(track.AudioPath);
        return File.Exists(full) ? (full, project.Title) : (null, project.Title);
    }

    internal static List<(string Token, int Weight)> ExtractMoodTokens(DramaScriptDocument? script)
    {
        var text = new StringBuilder();
        if (script is not null)
        {
            text.Append(script.Synopsis);
            foreach (var s in script.Shots)
            {
                text.Append(' ').Append(s.Narration);
                text.Append(' ').Append(s.Sfx);
                text.Append(' ').Append(s.VisualPrompt);
                if (s.Dialogue is not null)
                    foreach (var d in s.Dialogue) text.Append(' ').Append(d.Text);
            }
        }

        var raw = text.ToString();
        var list = new List<(string, int)>();
        void Add(string token, int w, params string[] patterns)
        {
            foreach (var p in patterns)
            {
                if (raw.Contains(p, StringComparison.OrdinalIgnoreCase)
                    || Regex.IsMatch(raw, p, RegexOptions.IgnoreCase))
                {
                    list.Add((token, w));
                    return;
                }
            }
        }

        Add("恐怖", 6, "凶宅", "鬼", "恐怖", "阴森", "惊悚", "horror");
        Add("悬疑", 5, "悬疑", "谜", "秘密", "诡异", "suspense");
        Add("紧张", 5, "紧张", "逃跑", "追逐", "心跳", "tense");
        Add("悲伤", 4, "哭", "离别", "死", "悲伤", "sad");
        Add("温馨", 3, "温暖", "家", "回忆", "温馨");
        Add("激烈", 4, "战斗", "冲突", "爆发", "高潮");
        Add("氛围", 3, "氛围", "ambient", "氛围感");

        if (list.Count == 0)
            list.Add(("氛围", 2));

        return list;
    }

    private string ResolveMusicPath(string relativePath)
    {
        var root = _options.StorageRoot;
        if (!Path.IsPathRooted(root))
        {
            root = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, root));
        }

        return Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
    }
}
