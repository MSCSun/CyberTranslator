using CyberTranslator.Core.Llm;
using System.Runtime.CompilerServices;
using System.Text;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Drama;

public interface IDramaScriptService
{
    Task<DramaScriptDocument> GenerateScriptAsync(
        Guid userId,
        DramaProjectEntity project,
        DramaEpisodeEntity episode,
        Guid? sourceChapterId,
        string? extraHint,
        CancellationToken ct,
        double? temperature = null,
        int? maxShots = null);

    Task<DramaScriptDocument> RefineStoryboardAsync(
        Guid userId,
        DramaProjectEntity project,
        DramaEpisodeEntity episode,
        DramaScriptDocument existing,
        string? extraHint,
        CancellationToken ct,
        double? temperature = null,
        int? maxShots = null);

    Task<DramaScriptDocument> GenerateCharacterSheetAsync(
        Guid userId,
        DramaProjectEntity project,
        DramaEpisodeEntity episode,
        DramaScriptDocument existing,
        string? extraHint,
        CancellationToken ct,
        double? temperature = null);

    IAsyncEnumerable<string> StreamScriptMarkdownAsync(
        Guid userId,
        DramaProjectEntity project,
        DramaEpisodeEntity episode,
        Guid? sourceChapterId,
        string? extraHint,
        CancellationToken ct,
        double? temperature = null);

    Task<string> LoadChapterSourceAsync(
        Guid userId,
        Guid novelId,
        Guid? chapterFromId,
        Guid? chapterToId,
        Guid? singleChapterId,
        int maxChars,
        CancellationToken ct);
}

public sealed class DramaScriptService : IDramaScriptService
{
    private readonly ModelRouter _router;
    private readonly INovelService _novelService;
    private readonly IDramaSkillService _skillService;
    private readonly INovelSensitiveWordChecker _sensitiveWords;
    private readonly DramaOptions _options;

    public DramaScriptService(
        ModelRouter router,
        INovelService novelService,
        IDramaSkillService skillService,
        INovelSensitiveWordChecker sensitiveWords,
        IOptions<DramaOptions> options)
    {
        _router = router;
        _novelService = novelService;
        _skillService = skillService;
        _sensitiveWords = sensitiveWords;
        _options = options.Value;
    }

    public async Task<DramaScriptDocument> GenerateScriptAsync(
        Guid userId,
        DramaProjectEntity project,
        DramaEpisodeEntity episode,
        Guid? sourceChapterId,
        string? extraHint,
        CancellationToken ct,
        double? temperature = null,
        int? maxShots = null)
    {
        var shotCap = ResolveMaxShots(maxShots);
        var prompt = await BuildScriptPromptAsync(userId, project, episode, sourceChapterId, extraHint, shotCap, ct);
        var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.DramaScript, ct);
        var raw = await resolved.Client.SendAsync(prompt, true, ct, resolved.ModelName, temperature);
        var doc = DramaScriptJson.ParseFromLlm(raw, shotCap);
        ValidateSensitive(doc);
        return doc;
    }

    public async Task<DramaScriptDocument> RefineStoryboardAsync(
        Guid userId,
        DramaProjectEntity project,
        DramaEpisodeEntity episode,
        DramaScriptDocument existing,
        string? extraHint,
        CancellationToken ct,
        double? temperature = null,
        int? maxShots = null)
    {
        var shotCap = ResolveMaxShots(maxShots);
        var skillContent = await _skillService.ResolveSkillContentAsync(userId, project.SkillId, ct);
        var hints = await _skillService.ResolveVisualHintsAsync(userId, project.SkillId, ct);
        var stylePrefix = DramaPromptBuilder.BuildStylePrefix(hints.VisualStylePrefix);

        var prompt = $"""
            你是专业漫剧分镜导演。请细化以下剧本的分镜，补充 visualPrompt、镜头时长与镜头语言。
            视觉风格前缀：{stylePrefix}
            目标总时长：{episode.TargetDurationSeconds} 秒
            最多镜头数：{shotCap}

            【SKILL】
            {skillContent}

            【现有剧本 JSON】
            {DramaScriptJson.Serialize(existing)}

            【额外要求】
            {extraHint ?? "无"}

            严格输出完整 JSON，格式与输入相同（synopsis, characters, shots）。
            shots 中每项必须有：index, durationSec(优先7-10), visualPrompt(纯中文画面描述，禁止任何文字/水印/字幕指令), narration, dialogue, shotSize, cameraMove, sfx(具体音效), characterNames(必须来自人物表姓名)。
            补充分镜时请把过短镜头合并拉长，并确保后 1/3 有高潮节奏；人物外貌描述须与人物表一致。
            不要 markdown 代码块。
            """;

        var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.DramaStoryboard, ct);
        var raw = await resolved.Client.SendAsync(prompt, true, ct, resolved.ModelName, temperature);
        var doc = DramaScriptJson.ParseFromLlm(raw, shotCap);
        ValidateSensitive(doc);
        return doc;
    }

    public async Task<DramaScriptDocument> GenerateCharacterSheetAsync(
        Guid userId,
        DramaProjectEntity project,
        DramaEpisodeEntity episode,
        DramaScriptDocument existing,
        string? extraHint,
        CancellationToken ct,
        double? temperature = null)
    {
        var skillContent = await _skillService.ResolveSkillContentAsync(userId, project.SkillId, ct);
        var hints = await _skillService.ResolveVisualHintsAsync(userId, project.SkillId, ct);
        var stylePrefix = DramaPromptBuilder.BuildStylePrefix(hints.VisualStylePrefix);

        var novelChars = await _novelService.GetCharactersAsync(userId, project.NovelId);
        var novelBlock = novelChars.Count == 0
            ? "（无小说角色卡）"
            : string.Join("\n", novelChars.Select(c =>
                $"- {c.Name}: 外貌={c.Appearance ?? "未设"}; 性格={c.Personality ?? "未设"}; 说话={c.SpeakingStyle ?? "未设"}"));

        var prompt = $"""
            你是漫剧人物设定师。请根据剧本与小说角色卡，产出可用于 AI 出图的「人物表」。
            视觉风格前缀（写入 imagePrompt 时保持一致）：{stylePrefix}

            【SKILL】
            {skillContent}

            【小说角色卡】
            {novelBlock}

            【当前剧本 JSON】
            {DramaScriptJson.Serialize(existing)}

            【额外要求】
            {extraHint ?? "无"}

            严格输出完整 JSON：synopsis 与 shots 尽量保持输入不变；characters 必须完整重写为数组，每项字段：
            - name, role, appearance, clothing, features, voiceHint（均为中文）
            - imagePrompt：纯中文正向提示词，锁定外貌/服装/标志特征，可复用风格前缀关键词；禁止画面文字描述
            - emotionPrompts：对象，含 neutral/happy/sad/angry/surprised 五个中文字符串（只改表情与微动作，不改发型服装五官）
            人物表是后续出图与动态的唯一外观依据，必须跨镜头可复用。
            不要 markdown 代码块。
            """;

        var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.DramaCharacter, ct);
        var raw = await resolved.Client.SendAsync(prompt, true, ct, resolved.ModelName, temperature);
        var parsed = DramaScriptJson.ParseFromLlm(raw, _options.MaxShotsPerEpisode);
        var merged = DramaScriptJson.MergeCharacters(existing, parsed.Characters);
        ValidateSensitive(merged);
        return merged;
    }

    public async IAsyncEnumerable<string> StreamScriptMarkdownAsync(
        Guid userId,
        DramaProjectEntity project,
        DramaEpisodeEntity episode,
        Guid? sourceChapterId,
        string? extraHint,
        [EnumeratorCancellation] CancellationToken ct,
        double? temperature = null)
    {
        var prompt = await BuildScriptPromptAsync(
            userId, project, episode, sourceChapterId, extraHint, _options.MaxShotsPerEpisode, ct);
        prompt += "\n\n请直接输出 Markdown 格式剧本（含镜头标题、旁白、对白），不要 JSON。";
        var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.DramaScript, ct);
        await foreach (var chunk in resolved.Client.StreamAsync(prompt, ct, resolved.ModelName, false, temperature))
        {
            yield return chunk;
        }
    }

    public async Task<string> LoadChapterSourceAsync(
        Guid userId,
        Guid novelId,
        Guid? chapterFromId,
        Guid? chapterToId,
        Guid? singleChapterId,
        int maxChars,
        CancellationToken ct)
    {
        var sb = new StringBuilder();
        if (singleChapterId.HasValue)
        {
            var content = await _novelService.GetChapterContentAsync(userId, novelId, singleChapterId.Value);
            if (!string.IsNullOrWhiteSpace(content?.Content))
            {
                sb.Append(content.Content);
            }
        }
        else if (chapterFromId.HasValue)
        {
            var chapters = await _novelService.GetChaptersAsync(userId, novelId);
            var ordered = chapters.OrderBy(c => c.ChapterNumber).ToList();
            var from = ordered.FirstOrDefault(c => c.Id == chapterFromId.Value);
            if (from is null) return string.Empty;

            var toNum = chapterToId.HasValue
                ? ordered.FirstOrDefault(c => c.Id == chapterToId.Value)?.ChapterNumber ?? from.ChapterNumber
                : from.ChapterNumber;

            foreach (var ch in ordered.Where(c => c.ChapterNumber >= from.ChapterNumber && c.ChapterNumber <= toNum))
            {
                var content = await _novelService.GetChapterContentAsync(userId, novelId, ch.Id);
                if (!string.IsNullOrWhiteSpace(content?.Content))
                {
                    sb.AppendLine($"【{ch.Title ?? $"第{ch.ChapterNumber}章"}】");
                    sb.AppendLine(content.Content);
                }
            }
        }

        var text = sb.ToString().Trim();
        if (text.Length > maxChars)
        {
            text = text[..maxChars] + "\n…（已截断）";
        }

        return text;
    }

    private int ResolveMaxShots(int? maxShots)
    {
        if (maxShots is null or <= 0) return _options.MaxShotsPerEpisode;
        return Math.Clamp(maxShots.Value, 4, Math.Max(4, _options.MaxShotsPerEpisode));
    }

    private async Task<string> BuildScriptPromptAsync(
        Guid userId,
        DramaProjectEntity project,
        DramaEpisodeEntity episode,
        Guid? sourceChapterId,
        string? extraHint,
        int maxShots,
        CancellationToken ct)
    {
        var skillContent = await _skillService.ResolveSkillContentAsync(userId, project.SkillId, ct);
        var source = await LoadChapterSourceAsync(
            userId,
            project.NovelId,
            project.ChapterFromId,
            project.ChapterToId,
            sourceChapterId,
            _options.MaxSourceChars,
            ct);

        if (string.IsNullOrWhiteSpace(source))
        {
            throw new InvalidOperationException("章节内容为空，无法生成剧本。");
        }

        var characters = await _novelService.GetCharactersAsync(userId, project.NovelId);
        var charBlock = characters.Count == 0
            ? "（无角色卡，请从正文推断）"
            : string.Join("\n", characters.Select(c =>
                $"- {c.Name}: 外貌={c.Appearance ?? "未设"}; 性格={c.Personality ?? "未设"}; 说话={c.SpeakingStyle ?? "未设"}"));

        const string jsonExample = """
            {"synopsis":"本集梗概","characters":[{"name":"关羽","role":"主角","appearance":"红脸长须浓眉","clothing":"绿袍金甲","features":"卧蚕眉，手提青龙偃月刀","voiceHint":"男声沉稳","imagePrompt":"国风动漫，红脸长须关羽，绿袍金甲，手提青龙偃月刀，面部清晰，无文字","emotionPrompts":{"neutral":"神情凝重平静","happy":"微微含笑","sad":"眉头紧锁含悲","angry":"怒目圆睁","surprised":"目光一凛"}}],"shots":[{"index":1,"durationSec":8,"narration":"旁白","dialogue":[{"speaker":"关羽","text":"对白"}],"visualPrompt":"夜色城门外，关羽提刀立于火把光中，半身特写，风吹战袍，电影侧光，无文字无水印","shotSize":"特写","cameraMove":"缓慢推近","sfx":"火把噼啪+夜风","characterNames":["关羽"]}]}
            """;

        return $"""
            你是专业短视频漫剧编剧兼分镜导演。请将小说章节改编为「可观看」的竖屏短剧脚本（原创改编，不逐句照搬）。
            目标时长约 {episode.TargetDurationSeconds} 秒，建议 8-{maxShots} 个镜头。

            【可观看硬性要求】
            1. 每镜 durationSec 优先 7~10 秒（开场钩子可用 6 秒，高潮必须 8~10 秒）；禁止大量 3~4 秒碎镜头。
            2. visualPrompt 必须是纯中文画面描述：只写场景、光影、人物动作、情绪与构图；严禁出现任何文字、标题、字幕、水印、招牌字、UI。
            3. characters 与 imagePrompt 一律中文；characterNames 必须与人物表 name 完全一致，保证人物库锁定。
            4. sfx 必填且具体（如「木门吱呀」「脚步回响」「远处风声」「急促心跳」），供后期音效合成。
            5. 后 1/3 镜头为情绪高潮；旁白与对白口语化，单镜台词不超过 25 字。
            6. 前 3 秒必须有强视觉钩子（异常细节 / 冲突动作 / 冲击构图）。
            7. 去 AI 味：避免塑料脸、过度磨皮、空洞眼神；强调服饰材质、尘土、火光、烟雾等真实细节。

            【SKILL 规范】
            {skillContent}

            【小说章节素材】
            {source}

            【角色设定】
            {charBlock}

            【项目前情/说明】
            {project.ContextSummary ?? project.Description ?? "无"}

            【额外要求】
            {extraHint ?? "无"}

            严格输出 JSON，不要 markdown 代码块，格式示例：
            {jsonExample}
            """;
    }

    private void ValidateSensitive(DramaScriptDocument doc)
    {
        var text = new StringBuilder(doc.Synopsis);
        foreach (var shot in doc.Shots)
        {
            if (!string.IsNullOrWhiteSpace(shot.Narration)) text.Append(shot.Narration);
            if (shot.Dialogue is not null)
            {
                foreach (var d in shot.Dialogue) text.Append(d.Text);
            }
        }

        var hits = _sensitiveWords.Scan(text.ToString());
        if (hits.Count > 0)
        {
            throw new InvalidOperationException($"剧本含敏感词：{string.Join("、", hits.Select(h => h.Word).Take(5))}");
        }
    }
}
