using CyberTranslator.Core.Llm;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services.Music;

public interface IMusicLyricsService
{
    IAsyncEnumerable<string> StreamLyricsAsync(
        Guid userId,
        GenerateLyricsRequest request,
        string? skillContent,
        CancellationToken ct);

    Task<string> GenerateStylePromptAsync(
        Guid userId,
        string? theme,
        string? mood,
        string? genre,
        string? skillContent,
        CancellationToken ct);

    Task<GeneratedMusicProjectIdea> GenerateProjectIdeaAsync(
        Guid userId,
        GenerateMusicProjectIdeaRequest request,
        string? skillContent,
        CancellationToken ct);

    Task<string> RewriteForSunoComplianceAsync(
        Guid userId,
        string lyrics,
        CancellationToken ct);
}

public sealed class MusicLyricsService : IMusicLyricsService
{
    private readonly ModelRouter _router;

    public MusicLyricsService(ModelRouter router)
    {
        _router = router;
    }

    public async IAsyncEnumerable<string> StreamLyricsAsync(
        Guid userId,
        GenerateLyricsRequest request,
        string? skillContent,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var prompt = BuildLyricsPrompt(request, skillContent);
        var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.Music, ct);
        await foreach (var chunk in resolved.Client.StreamAsync(prompt, ct, resolved.ModelName))
        {
            yield return chunk;
        }
    }

    public async Task<string> GenerateStylePromptAsync(
        Guid userId,
        string? theme,
        string? mood,
        string? genre,
        string? skillContent,
        CancellationToken ct)
    {
        var skillBlock = string.IsNullOrWhiteSpace(skillContent)
            ? ""
            : $"\n\n【项目 SKILL 规范】\n{skillContent.Trim()}\n请优先遵循 SKILL 中的英文 Style Tags 风格。";

        var prompt = $"""
            你是专业音乐制作人。请根据以下信息，写一段 1-3 句的英文音乐风格 Prompt（style_tags），供 Suno 使用。
            只输出英文 Prompt 正文，逗号分隔风格词，不要解释。
            主题：{theme ?? "未指定"}
            情绪：{mood ?? "未指定"}
            风格：{genre ?? "未指定"}
            {skillBlock}
            """;
        var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.Music, ct);
        return (await resolved.Client.SendAsync(prompt, false, ct, resolved.ModelName)).Trim();
    }

    public async Task<GeneratedMusicProjectIdea> GenerateProjectIdeaAsync(
        Guid userId,
        GenerateMusicProjectIdeaRequest request,
        string? skillContent,
        CancellationToken ct)
    {
        var prompt = BuildProjectIdeaPrompt(request, skillContent);
        var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.Music, ct);
        var raw = await resolved.Client.SendAsync(prompt, true, ct, resolved.ModelName);
        return ParseProjectIdea(raw);
    }

    private static string BuildLyricsPrompt(GenerateLyricsRequest request, string? skillContent)
    {
        var language = string.IsNullOrWhiteSpace(request.Language) ? "中文" : request.Language!.Trim();
        var plan = MusicLyricsStructure.PlanForDuration(request.TargetDurationSeconds);
        var minutes = plan.TargetDurationSeconds / 60;
        var seconds = plan.TargetDurationSeconds % 60;
        var durationLabel = seconds > 0 ? $"{minutes} 分 {seconds} 秒" : $"{minutes} 分钟";

        var sb = new StringBuilder();
        sb.AppendLine("你是专业作词人。请根据以下要求创作完整歌词，必须写够目标时长的可演唱内容。");
        if (!string.IsNullOrWhiteSpace(skillContent))
        {
            sb.AppendLine("【创作 SKILL】");
            sb.AppendLine(skillContent.Trim());
        }
        sb.AppendLine($"语言：{language}");
        sb.AppendLine($"主题：{request.Theme ?? "自由发挥"}");
        sb.AppendLine($"情绪：{request.Mood ?? "温暖"}");
        sb.AppendLine($"风格：{request.Genre ?? "流行"}");
        sb.AppendLine($"目标歌曲时长：约 {durationLabel}（{plan.TargetDurationSeconds} 秒）");
        sb.AppendLine();
        sb.AppendLine("【篇幅要求 — 必须遵守】");
        sb.AppendLine($"- 歌词总行数不少于 {plan.MinimumLines} 行（含段落标记行以外的可演唱句）");
        sb.AppendLine($"- 总字数不少于 {plan.MinimumChars} 字（中文按字计，英文按词计）");
        sb.AppendLine("- 禁止只写一段主歌 + 一段副歌的短歌；必须按下方结构写满");
        sb.AppendLine($"- {plan.PacingNotes}");
        sb.AppendLine();
        sb.AppendLine("【必须采用的段落结构】");
        sb.AppendLine(plan.StructureDescription.Trim());
        sb.AppendLine();
        sb.AppendLine("格式要求：");
        sb.AppendLine("- 使用 [Verse]、[Chorus]、[Bridge]、[Outro] 等段落标记，可标注 [Verse 1]、[Chorus] 等");
        sb.AppendLine("- 只输出歌词，不要标题、解释或 Markdown");
        sb.AppendLine("- 副歌重复时保留完整副歌正文，不要用「同上」或省略号代替");
        sb.AppendLine("Suno 合规要求（必须遵守）：");
        sb.AppendLine(MusicSunoCompliance.LyricsPromptRules);
        return sb.ToString();
    }

    public async Task<string> RewriteForSunoComplianceAsync(
        Guid userId,
        string lyrics,
        CancellationToken ct)
    {
        var prompt = $"""
            你是专业作词人。以下歌词被 Suno AI 判定可能含有版权或过于接近已有作品，请重写为全新原创歌词。

            要求：
            - 保留原主题、情绪、叙事方向与段落结构（[Verse]、[Chorus] 等标记）
            - 必须 100% 原创，不得引用、改写或模仿任何已有歌曲、歌词名句
            - 不得出现真实歌手、乐队、歌曲、专辑、电影名称
            - 只输出歌词正文，不要解释

            原歌词：
            {lyrics.Trim()}
            """;
        var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.Music, ct);
        return MusicSunoCompliance.PrepareLyrics(
            (await resolved.Client.SendAsync(prompt, false, ct, resolved.ModelName)).Trim());
    }

    private static string BuildProjectIdeaPrompt(GenerateMusicProjectIdeaRequest request, string? skillContent)
    {
        var hint = string.IsNullOrWhiteSpace(request.Hint) ? "自由发挥，给出有创意且可落地的音乐项目方案" : request.Hint.Trim();
        var genre = string.IsNullOrWhiteSpace(request.GenrePreference) ? "不限" : request.GenrePreference.Trim();
        var mood = string.IsNullOrWhiteSpace(request.MoodPreference) ? "不限" : request.MoodPreference.Trim();
        var skillBlock = string.IsNullOrWhiteSpace(skillContent) ? "" : $"\n【参考 SKILL】\n{skillContent.Trim()}\n";
        const string jsonExample = "{\"title\":\"项目标题\",\"genre\":\"流行\",\"moodTags\":\"温暖,励志\",\"description\":\"2-4句项目描述\"}";

        return $"""
            你是专业音乐策划。请根据用户方向，生成一个可立即开做的 AI 音乐项目方案。
            {skillBlock}
            【用户方向】
            {hint}

            【偏好风格】{genre}
            【偏好情绪】{mood}

            严格输出 JSON，不要 markdown 代码块：
            {jsonExample}
            """;
    }

    private static GeneratedMusicProjectIdea ParseProjectIdea(string raw)
    {
        var json = ExtractJson(raw) ?? raw.Trim();
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var title = ReadString(root, "title");
            if (string.IsNullOrWhiteSpace(title))
            {
                throw new InvalidOperationException("AI 未返回有效项目标题。");
            }

            return new GeneratedMusicProjectIdea(
                title.Trim(),
                ReadString(root, "genre"),
                ReadString(root, "moodTags"),
                ReadString(root, "description"));
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"AI 返回格式无效，请重试。{ex.Message}");
        }
    }

    private static string? ReadString(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value)) return null;
        return value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : value.ToString().Trim();
    }

    private static string? ExtractJson(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        return text[start..(end + 1)];
    }
}
