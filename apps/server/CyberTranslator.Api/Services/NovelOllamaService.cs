using CyberTranslator.Core.Llm;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services;

public interface INovelOllamaService
{
    /// <summary>解析参考小说，返回风格分析 + 大纲 Markdown + SKILL.md</summary>
    Task<ParseOllamaResult> ParseReferenceAsync(string referenceText, string userDescription, CancellationToken ct);

    /// <summary>生成角色列表（JSON 格式）</summary>
    Task<IReadOnlyList<CharacterOllamaResult>> GenerateCharactersAsync(string outlineMarkdown, string skillMarkdown, CancellationToken ct);

    IReadOnlyList<CharacterOllamaResult> ParseCharactersResponse(string rawText);

    IReadOnlyList<CharacterOllamaResult> ParseCharactersFromMarkdown(string markdown);

    /// <summary>生成角色关系（JSON 格式）</summary>
    Task<IReadOnlyList<RelationOllamaResult>> GenerateRelationsAsync(
        IReadOnlyList<CharacterOllamaResult> characters, string outlineMarkdown, CancellationToken ct);

    /// <summary>生成章节列表 + 每集描述</summary>
    Task<IReadOnlyList<ChapterOllamaResult>> GenerateChaptersAsync(
        string outlineMarkdown, string skillMarkdown, int chapterCount, int wordCountPerChapter, CancellationToken ct);

    Task<IReadOnlyList<VolumeOllamaResult>> GenerateVolumesAsync(
        string outlineMarkdown, string skillMarkdown, int totalChapterCount, int chaptersPerVolume, int wordCountPerChapter, CancellationToken ct);

    Task<IReadOnlyList<ChapterOllamaResult>> GenerateVolumeChaptersAsync(
        string outlineMarkdown, string skillMarkdown, VolumeOllamaResult volume, int wordCountPerChapter, CancellationToken ct,
        int? batchStart = null, int? batchEnd = null, string? existingChaptersContext = null);

    IReadOnlyList<ChapterOllamaResult> ParseVolumeChaptersResponse(
        string rawText, VolumeOllamaResult volume, int rangeStart, int rangeEnd);

    IAsyncEnumerable<string> StreamGenerateVolumeChaptersRawAsync(
        string outlineMarkdown, string skillMarkdown, VolumeOllamaResult volume, int wordCountPerChapter,
        int batchStart, int batchEnd, string? existingChaptersContext, CancellationToken ct);

    Task<string> GenerateVolumeSkillAsync(
        string outlineMarkdown, VolumeOllamaResult volume, string volumeChaptersContent, CancellationToken ct);

    /// <summary>从关键词生成 SKILL</summary>
    Task<string> GenerateSkillFromKeywordsAsync(string keywords, CancellationToken ct);

    /// <summary>生成章节级 SKILL（基于本章+所有历史章节）</summary>
    Task<string> GenerateChapterSkillAsync(
        string outlineMarkdown, string baseSkillMarkdown,
        string allPreviousChapters, string currentChapterDescription,
        CancellationToken ct);

    /// <summary>刷新短篇小说全书 SKILL（单篇一体，非章节 SKILL）</summary>
    Task<string> RefreshShortStorySkillAsync(
        string title,
        string overview,
        string outlineMarkdown,
        string currentSkillMarkdown,
        string? existingContent,
        string audienceLabel,
        CancellationToken ct);

    /// <summary>生成单章正文</summary>
    IAsyncEnumerable<string> GenerateChapterContentAsync(
        int chapterNumber, string chapterTitle, string chapterDescription,
        string outlineMarkdown, string skillMarkdown, string? chapterSkillMarkdown,
        string charactersJson, string continuityContext, int wordCountTarget,
        int audienceGender, CancellationToken ct);

    /// <summary>生成短篇小说正文（单篇完整故事）</summary>
    IAsyncEnumerable<string> GenerateShortStoryContentAsync(
        string title,
        string overview,
        string? genre,
        string audienceLabel,
        string? contentTags,
        string skillMarkdown,
        int maxWordCount,
        CancellationToken ct);

    string BuildShortStoryContentPrompt(
        string title,
        string overview,
        string? genre,
        string audienceLabel,
        string? contentTags,
        string skillMarkdown,
        int maxWordCount);

    /// <summary>短篇偏短时扩写至目标字数区间</summary>
    IAsyncEnumerable<string> ExpandShortStoryContentAsync(
        string draft,
        string title,
        string overview,
        string skillMarkdown,
        int maxWordCount,
        int currentWordCount,
        CancellationToken ct);

    (string Prompt, bool AppendContinuation, int MaxTokens) PrepareShortStoryExpand(
        string draft,
        string title,
        string overview,
        string skillMarkdown,
        int maxWordCount,
        int currentWordCount);

    IAsyncEnumerable<string> StreamWritingPromptAsync(string prompt, int? maxTokens, CancellationToken ct);

    /// <summary>结合范本知识和用户创意生成完整创作框架</summary>
    Task<CreativeFrameworkOllamaResult> GenerateCreativeFrameworkAsync(
        string analysisMarkdown, string userDescription, string creativeBrief,
        int chapterCount, int wordCountPerChapter, int audienceGender, CancellationToken ct);

    /// <summary>检查章节一致性</summary>
    Task<string> CheckChapterConsistencyAsync(
        string outlineMarkdown, string worldbuildingMarkdown, string charactersMarkdown,
        string previousChapters, string chapterContent, CancellationToken ct);

    /// <summary>润色章节并去除 AI 味</summary>
    Task<string> PolishChapterAsync(
        string chapterContent, string skillMarkdown, string consistencyReport,
        int minWordCount, string? polishInstruction, CancellationToken ct);

    /// <summary>润色完整短篇小说（单篇一体）</summary>
    Task<string> PolishShortStoryAsync(
        string content,
        string skillMarkdown,
        int maxWordCount,
        int referenceWordCount,
        string? polishInstruction,
        CancellationToken ct);

    /// <summary>识别章节正文中的错别字</summary>
    Task<IReadOnlyList<TypoOllamaResult>> DetectTyposAsync(string chapterContent, CancellationToken ct);

    /// <summary>为命中敏感词生成适合小说语境的替换写法</summary>
    Task<IReadOnlyDictionary<string, SensitiveWordReplacementSuggestion>> SuggestSensitiveWordReplacementsAsync(
        string chapterContent,
        IReadOnlyList<SensitiveWordHitItem> hits,
        IReadOnlyDictionary<string, string> presetReplacements,
        CancellationToken ct,
        Func<string, Task>? onStreamChunk = null);

    /// <summary>AI 补充检测词库未覆盖的敏感词</summary>
    Task<IReadOnlyList<SensitiveWordHitItem>> DetectSensitiveWordsSupplementAsync(
        string chapterContent,
        IReadOnlyList<SensitiveWordHitItem> existingHits,
        SensitiveWordCatalogInfo catalog,
        CancellationToken ct,
        Func<string, Task>? onStreamChunk = null);

    /// <summary>清理模型输出中的思考过程，只保留正文</summary>
    string CleanGeneratedContent(string text);

    /// <summary>解析当前用户的写作模型配置（远程或本地回退）</summary>
    Task<ResolvedModel> ResolveWritingModelAsync(CancellationToken ct);

    /// <summary>分析单章内容，提取概要与人物</summary>
    Task<ChapterAnalysisOllamaResult> AnalyzeChapterAsync(
        string chapterContent, int chapterNumber, string existingCharactersSummary, CancellationToken ct);

    IAsyncEnumerable<string> StreamAnalyzeChapterRawAsync(
        string chapterContent, int chapterNumber, string existingCharactersSummary, CancellationToken ct);

    ChapterAnalysisOllamaResult ParseChapterAnalysisResponse(string rawText);

    /// <summary>合并跨章人物档案</summary>
    Task<IReadOnlyList<CharacterProfileOllamaResult>> MergeCharactersAsync(
        IReadOnlyList<CharacterProfileOllamaResult> existingProfiles,
        IReadOnlyList<CharacterProfileOllamaResult> newProfiles,
        CancellationToken ct);

    IAsyncEnumerable<string> StreamMergeCharactersRawAsync(
        IReadOnlyList<CharacterProfileOllamaResult> existingProfiles,
        IReadOnlyList<CharacterProfileOllamaResult> newProfiles,
        CancellationToken ct);

    IReadOnlyList<CharacterProfileOllamaResult> ParseMergeCharactersResponse(string rawText);

    /// <summary>根据已生成正文校准人物库：剔除未出场人物，补充正文人物</summary>
    Task<IReadOnlyList<CharacterProfileOllamaResult>> ReconcileCharactersFromContentAsync(
        IReadOnlyList<CharacterProfileOllamaResult> existingProfiles,
        IReadOnlyList<CharacterProfileOllamaResult> contentProfiles,
        IReadOnlyList<(int ChapterNumber, string Summary, IReadOnlyList<string> CharacterNames)> chapterEvidence,
        CancellationToken ct);

    /// <summary>基于章节概要与人物库汇总世界观与大纲</summary>
    Task<SynthesizeReferenceOllamaResult> SynthesizeReferenceAsync(
        IReadOnlyList<(int ChapterNumber, string Summary)> chapterSummaries,
        string characterMdContents,
        string userDescription,
        CancellationToken ct);

    IAsyncEnumerable<string> StreamSynthesizeReferenceRawAsync(
        IReadOnlyList<(int ChapterNumber, string Summary)> chapterSummaries,
        string characterMdContents,
        string userDescription,
        CancellationToken ct);

    SynthesizeReferenceOllamaResult ParseSynthesizeReferenceResponse(string rawText);

    /// <summary>流式输出模型原始文本（供 Hub 转发至前端打字机展示）</summary>
    IAsyncEnumerable<string> StreamTextAsync(string prompt, CancellationToken ct, bool jsonMode = false);

    IAsyncEnumerable<string> StreamCreativeFrameworkRawAsync(
        string analysisMarkdown, string userDescription, string creativeBrief,
        int chapterCount, int wordCountPerChapter, int audienceGender, CancellationToken ct);

    CreativeFrameworkOllamaResult ParseCreativeFrameworkResponse(string rawText, int chapterCount);

    IAsyncEnumerable<string> StreamGenerateCharactersRawAsync(
        string outlineMarkdown, string skillMarkdown, CancellationToken ct);

    /// <summary>根据创作方向流式生成短篇选题 JSON</summary>
    IAsyncEnumerable<string> StreamSuggestShortStoryTopicsRawAsync(
        string material, int count, int audienceGender, string? genreHint, CancellationToken ct);

    /// <summary>解析选题 JSON 为结构化列表</summary>
    IReadOnlyList<ShortStoryBatchTopicInput> ParseSuggestShortStoryTopicsResponse(string rawText);
}

public sealed record ParseOllamaResult(
    string StyleAnalysis,
    string StructureAnalysis,
    string OutlineMarkdown,
    string SkillMarkdown,
    string AnalysisMarkdown);

public sealed record CharacterOllamaResult(
    string Name,
    string? Alias,
    string Role,
    string Description,
    string Personality,
    string Backstory,
    string Appearance,
    string Goal,
    int SortOrder);

public sealed record RelationOllamaResult(
    int SourceIndex,
    int TargetIndex,
    string RelationType,
    string Description,
    double Strength);

public sealed record ChapterOllamaResult(
    int ChapterNumber,
    string Title,
    string Description);

public sealed record VolumeOllamaResult(
    int VolumeNumber,
    string Name,
    string Description,
    string MainPlot,
    string EmotionalArc,
    int ChapterStart,
    int ChapterEnd);

public sealed record CreativeFrameworkOllamaResult(
    string OutlineMarkdown,
    string WorldbuildingMarkdown,
    string CharacterMarkdown,
    string FrameworkMarkdown,
    IReadOnlyList<ChapterOllamaResult> Chapters,
    string? NewTitle = null);

public sealed record CharacterProfileOllamaResult(
    string Name,
    string? Alias,
    string Role,
    string Description,
    string Personality,
    string Backstory,
    string Appearance,
    string Goal,
    string SpeakingStyle,
    string HabitualActions,
    string Relationships,
    string PlotState,
    int SortOrder);

public sealed record ChapterAnalysisOllamaResult(
    string Summary,
    IReadOnlyList<CharacterProfileOllamaResult> Characters);

public sealed record SynthesizeReferenceOllamaResult(
    string OutlineMarkdown,
    string WorldbuildingMarkdown,
    string AnalysisMarkdown,
    string SkillMarkdown,
    string StyleAnalysis,
    string StructureAnalysis);

public sealed class NovelOllamaService : INovelOllamaService
{
    private readonly ModelRouter _router;
    private readonly ICurrentUserAccessor _userAccessor;
    private readonly ILogger<NovelOllamaService> _logger;
    private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    public NovelOllamaService(
        ModelRouter router,
        ICurrentUserAccessor userAccessor,
        ILogger<NovelOllamaService> logger)
    {
        _router = router;
        _userAccessor = userAccessor;
        _logger = logger;
    }

    public async Task<ParseOllamaResult> ParseReferenceAsync(
        string referenceText, string userDescription, CancellationToken ct)
    {
        var referencePreview = referenceText.Length > 8000
            ? referenceText[..8000] + "\n\n[……中间省略……]\n\n" + referenceText[^4000..]
            : referenceText;

        var jsonFormat = """{"book_outline":"...","worldbuilding":"...","characters":"...","style_features":"...","plot_pacing":"...","style_analysis":"...","structure_analysis":"..."}""";
        var analysisPrompt = $"""
你是资深小说编辑和网文策划。请对用户上传的【范本小说】进行清洗、拆解和结构化预处理。

必须只输出一个 JSON 对象（不要 markdown 代码块，不要其他文字）：
{jsonFormat}

字段要求：
- book_outline: 全书大纲，提取故事整体结构、主线脉络、阶段目标、结局走向，600~1000字。
- worldbuilding: 世界观设定，包括时代背景、规则系统、势力组织、地域/场景、社会秩序，500~900字。
- characters: 角色档案，列出主要角色的性格、背景、动机、成长线和关系，600~1000字。
- style_features: 文风特征，包括语言风格、叙述视角、句式节奏、对话特点、描写偏好、爽点/悬念表达，500~900字。
- plot_pacing: 情节节奏，包括关键情节点、情感节点、冲突升级、章节钩子和高潮分布，500~900字。
- style_analysis: 对范本文风的综合分析，300~500字。
- structure_analysis: 对范本叙事结构的综合分析，300~500字。

分析时只抽取可学习的结构、技法和设定模式，不要照搬原文表达。

【范本小说】：
{referencePreview}

【用户初始创作需求】：
{userDescription}
""";
        var json = await CallOllamaJsonAsync(analysisPrompt, ct);
        var bookOutline = GetString(json, "book_outline");
        var worldbuilding = GetString(json, "worldbuilding");
        var characters = GetString(json, "characters");
        var styleFeatures = GetString(json, "style_features");
        var plotPacing = GetString(json, "plot_pacing");
        var style = GetString(json, "style_analysis");
        var structure = GetString(json, "structure_analysis");

        var analysisMarkdown = $"""
# 范本小说结构化解析文档

## 全书大纲
{bookOutline}

## 世界观设定
{worldbuilding}

## 角色档案
{characters}

## 文风特征
{styleFeatures}

## 情节节奏
{plotPacing}

## 综合文风分析
{style}

## 综合结构分析
{structure}
""";

        var outline = $"""
# 范本结构提取：全书大纲

{bookOutline}

## 可复用叙事结构
{structure}
""";

        var skill = $"""
# 范本文风与创作约束 SKILL

## 文风特征
{styleFeatures}

## 节奏控制
{plotPacing}

## 结构分析
{structure}

## 后续创作要求
- 学习范本的结构、节奏和表达倾向，但不得复刻范本具体人物、桥段和原句。
- 章节生成时优先保持角色动机一致、世界观规则一致、情绪推进自然。
- 对话避免机械说明，尽量通过动作、选择和冲突体现性格。

{NovelProseConstraints.BookSkillAppendix}
""";

        return new ParseOllamaResult(style, structure, outline, skill, analysisMarkdown);
    }

    public async Task<IReadOnlyList<CharacterOllamaResult>> GenerateCharactersAsync(
        string outlineMarkdown, string skillMarkdown, CancellationToken ct)
    {
        var outlinePreview = Truncate(outlineMarkdown, 4000);
        var skillPreview = Truncate(skillMarkdown, 3000);

        var prompt = $"""
根据以下小说大纲和写作指南，为这部小说设计主要角色。

输出一个 JSON 数组（不要 markdown 代码块标记），每个元素包含：
- name: 角色名
- alias: 别名/绰号（可选）
- role: 角色定位（主角/反派/重要配角/配角）
- description: 角色简介（100~200字）
- personality: 性格特点（50~100字）
- backstory: 背景故事（100~200字）
- appearance: 外貌描写（50~100字）
- goal: 角色目标/动机（50~100字）
- sort_order: 排序（数字，主角为1）

建议角色数量：5~12个，涵盖主角、反派、重要配角。

【大纲】：
{outlinePreview}

【写作指南】：
{skillPreview}
""";

        var json = await CallOllamaJsonAsync(prompt, ct);
        return ParseCharactersJson(json);
    }

    public IReadOnlyList<CharacterOllamaResult> ParseCharactersResponse(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return Array.Empty<CharacterOllamaResult>();
        }

        try
        {
            var text = StripCodeFences(rawText);
            var jsonStr = ExtractJson(text);
            if (jsonStr is null)
            {
                return Array.Empty<CharacterOllamaResult>();
            }

            using var doc = JsonDocument.Parse(jsonStr);
            return ParseCharactersJson(doc.RootElement);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ParseCharactersResponse failed");
            return Array.Empty<CharacterOllamaResult>();
        }
    }

    public IReadOnlyList<CharacterOllamaResult> ParseCharactersFromMarkdown(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return Array.Empty<CharacterOllamaResult>();
        }

        var results = new List<CharacterOllamaResult>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in Regex.Matches(
                     markdown,
                     @"^#{1,4}\s*(?:(主角|反派|重要配角|配角|女主|男主)[：:\s\-]*)?(.+?)\s*$",
                     RegexOptions.Multiline))
        {
            if (TryAddMarkdownCharacter(results, seen, match.Groups[2].Value, match.Groups[1].Value))
            {
                continue;
            }
        }

        foreach (Match match in Regex.Matches(
                     markdown,
                     @"^[\-\*]\s*(?:\*\*)?([^*\(（\n：:]+?)(?:\*\*)?(?:[（(]([^)）]+)[)）])?",
                     RegexOptions.Multiline))
        {
            TryAddMarkdownCharacter(results, seen, match.Groups[1].Value, match.Groups[2].Value);
        }

        return results.Take(12).ToList();
    }

    private static bool TryAddMarkdownCharacter(
        List<CharacterOllamaResult> results,
        HashSet<string> seen,
        string rawName,
        string rawRole)
    {
        var name = rawName.Trim().Trim('*', '【', '】', '「', '」', '：', ':');
        if (name.Length is < 2 or > 12)
        {
            return false;
        }

        if (!seen.Add(name))
        {
            return false;
        }

        var role = rawRole.Trim();
        if (string.IsNullOrWhiteSpace(role))
        {
            role = "配角";
        }

        results.Add(new CharacterOllamaResult(
            name,
            null,
            role,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            results.Count + 1));
        return true;
    }

    private IReadOnlyList<CharacterOllamaResult> ParseCharactersJson(JsonElement json)
    {
        var candidates = new List<JsonElement> { json };
        if (json.ValueKind == JsonValueKind.Object)
        {
            foreach (var key in new[] { "characters", "character_list", "main_characters", "roles", "角色", "角色列表", "主要角色", "人物", "人物列表" })
            {
                if (json.TryGetProperty(key, out var nested))
                {
                    candidates.Add(nested);
                }
            }
        }

        var results = new List<CharacterOllamaResult>();
        foreach (var candidate in candidates)
        {
            var array = FindArray(candidate);
            foreach (var item in ToArrayItems(array))
            {
                if (TryParseCharacterItem(item, results.Count + 1) is { } character)
                {
                    results.Add(character);
                }
            }

            if (results.Count > 0)
            {
                break;
            }
        }

        return results;
    }

    private CharacterOllamaResult? TryParseCharacterItem(JsonElement item, int defaultSortOrder)
    {
        if (item.ValueKind == JsonValueKind.String)
        {
            var name = item.GetString()?.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            return new CharacterOllamaResult(
                name, null, "配角", name, string.Empty, string.Empty, string.Empty, string.Empty, defaultSortOrder);
        }

        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var parsedName = FirstString(item, "name", "姓名", "角色名", "名称", "Name", "character_name", "characterName");
        if (string.IsNullOrWhiteSpace(parsedName))
        {
            return null;
        }

        return NovelCharacterNormalizer.Normalize(new CharacterOllamaResult(
            parsedName,
            FirstNullableString(item, "alias", "别名", "绰号", "身份", "Alias"),
            FirstString(item, "role", "角色定位", "定位", "类型", "Role") is { Length: > 0 } role ? role : "配角",
            FirstString(item, "description", "简介", "角色简介", "描述", "Description"),
            FirstString(item, "personality", "性格", "性格特点", "Personality"),
            FirstString(item, "backstory", "背景", "背景故事", "过往", "Backstory"),
            FirstString(item, "appearance", "外貌", "外貌描写", "Appearance"),
            FirstString(item, "goal", "目标", "动机", "角色目标", "Goal"),
            TryGetInt(item, "sort_order", "sortOrder", "排序") ?? defaultSortOrder));
    }

    public async Task<IReadOnlyList<RelationOllamaResult>> GenerateRelationsAsync(
        IReadOnlyList<CharacterOllamaResult> characters, string outlineMarkdown, CancellationToken ct)
    {
        var charList = string.Join("\n",
            characters.Select((c, i) => $"{i}. {c.Name}（{c.Role}）— {c.Description}"));
        var outlinePreview = Truncate(outlineMarkdown, 3000);

        var prompt = $"""
根据以下角色列表和小说大纲，分析角色之间的关系。

输出一个 JSON 数组（不要 markdown 代码块标记），每个元素包含：
- source_index: 源角色索引（数字，对应上面角色列表的序号）
- target_index: 目标角色索引
- relation_type: 关系类型（如：盟友/敌对/恋人/师徒/主仆/同门/宿敌/战友等）
- description: 关系描述（20~50字）
- strength: 关系强度（0.0~1.0 之间的浮点数）

至少输出角色总数*2 条关系。

【角色列表】：
{charList}

【大纲】：
{outlinePreview}
""";

        var json = await CallOllamaJsonAsync(prompt, ct);

        var candidates = new List<JsonElement> { json };
        if (json.ValueKind == JsonValueKind.Object)
        {
            foreach (var key in new[] { "relations", "relationships", "character_relations", "links", "关系", "角色关系", "人物关系" })
            {
                if (json.TryGetProperty(key, out var nested))
                {
                    candidates.Add(nested);
                }
            }
        }

        var results = new List<RelationOllamaResult>();
        foreach (var candidate in candidates)
        {
            var array = FindArray(candidate);
            foreach (var item in ToArrayItems(array))
            {
                if (TryParseRelationItem(item) is { } relation)
                {
                    results.Add(relation);
                }
            }

            if (results.Count > 0)
            {
                break;
            }
        }

        return results;
    }

    private RelationOllamaResult? TryParseRelationItem(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return new RelationOllamaResult(
            TryGetInt(item, "source_index", "sourceIndex", "源角色索引", "source", "from") ?? 0,
            TryGetInt(item, "target_index", "targetIndex", "目标角色索引", "target", "to") ?? 0,
            FirstString(item, "relation_type", "relationType", "关系类型", "type", "relation"),
            FirstString(item, "description", "描述", "关系描述"),
            TryGetDouble(item, "strength", "关系强度") ?? 0.5
        );
    }

    public async Task<IReadOnlyList<ChapterOllamaResult>> GenerateChaptersAsync(
        string outlineMarkdown, string skillMarkdown, int chapterCount, int wordCountPerChapter, CancellationToken ct)
    {
        var outlinePreview = Truncate(outlineMarkdown, 4000);
        var skillPreview = Truncate(skillMarkdown, 2000);

        var prompt = $"""
根据以下小说大纲，规划 {chapterCount} 章的详细目录。每章目标字数 {wordCountPerChapter} 字。

输出一个 JSON 数组（不要 markdown 代码块标记），每个元素包含：
- chapter_number: 章节序号（数字）
- title: 章节标题
- description: 本章内容描述（50~150字）

【大纲】：
{outlinePreview}

【写作指南】：
{skillPreview}
""";

        var json = await CallOllamaJsonAsync(prompt, ct);
        var array = FindArray(json);
        var chapterItems = ToArrayItems(array);

        var results = new List<ChapterOllamaResult>();
        foreach (var item in chapterItems)
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            var chapterNumber = TryGetInt(item,
                "chapter_number", "chapterNumber", "number", "no", "index", "序号", "章节序号", "第几章") ?? results.Count + 1;
            results.Add(new ChapterOllamaResult(
                chapterNumber,
                FirstString(item, "title", "chapter_title", "chapterTitle", "标题", "章节标题"),
                FirstString(item, "description", "summary", "outline", "content", "本章内容描述", "章节描述", "简介", "概要")
            ));
        }

        if (results.Count == 0)
        {
            _logger.LogError("GenerateChapters: expected chapter array/object but got {Kind}. JSON: {Json}",
                array.ValueKind, json.ToString()[..Math.Min(json.ToString().Length, 500)]);
        }

        return results;
    }

    public async Task<IReadOnlyList<VolumeOllamaResult>> GenerateVolumesAsync(
        string outlineMarkdown, string skillMarkdown, int totalChapterCount, int chaptersPerVolume, int wordCountPerChapter, CancellationToken ct)
    {
        var volumeCount = (int)Math.Ceiling((double)totalChapterCount / chaptersPerVolume);
        var prompt = $$"""
你是长篇小说总编。根据全书大纲，为一部超长篇小说生成分卷规划。

只输出 JSON 数组，不要输出说明。每个元素包含：
{
  "volume_number": 1,
  "name": "卷名",
  "description": "本卷简介",
  "main_plot": "本卷主线剧情",
  "emotional_arc": "本卷情绪曲线",
  "chapter_start": 1,
  "chapter_end": 100
}

总章节数：{{totalChapterCount}}
每卷章节数：{{chaptersPerVolume}}
预计卷数：{{volumeCount}}
每章目标字数：不少于 {{wordCountPerChapter}} 字
要求：只规划每卷，不要把全书压缩成少数章节。

【全书大纲】：
{{Truncate(outlineMarkdown, 5000)}}

【写作指南】：
{{Truncate(skillMarkdown, 2500)}}
""";

        var json = await CallOllamaJsonAsync(prompt, ct);
        var items = ToArrayItems(FindArray(json));
        var results = new List<VolumeOllamaResult>();
        foreach (var item in items)
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            var number = TryGetInt(item, "volume_number", "volumeNumber", "number", "卷号", "序号") ?? results.Count + 1;
            var start = TryGetInt(item, "chapter_start", "chapterStart", "起始章节") ?? ((number - 1) * chaptersPerVolume + 1);
            var end = TryGetInt(item, "chapter_end", "chapterEnd", "结束章节") ?? Math.Min(number * chaptersPerVolume, totalChapterCount);
            results.Add(new VolumeOllamaResult(
                number,
                FirstString(item, "name", "title", "卷名", "标题") is { Length: > 0 } name ? name : $"第{number}卷",
                FirstString(item, "description", "summary", "简介", "描述"),
                FirstString(item, "main_plot", "mainPlot", "主线剧情", "本卷主线"),
                FirstString(item, "emotional_arc", "emotionalArc", "情绪曲线", "情感线"),
                start,
                end));
        }

        if (results.Count == 0)
        {
            for (var i = 1; i <= volumeCount; i++)
            {
                results.Add(new VolumeOllamaResult(i, $"第{i}卷", "", "", "", (i - 1) * chaptersPerVolume + 1, Math.Min(i * chaptersPerVolume, totalChapterCount)));
            }
        }
        return results;
    }

    public async Task<IReadOnlyList<ChapterOllamaResult>> GenerateVolumeChaptersAsync(
        string outlineMarkdown, string skillMarkdown, VolumeOllamaResult volume, int wordCountPerChapter, CancellationToken ct,
        int? batchStart = null, int? batchEnd = null, string? existingChaptersContext = null)
    {
        var rangeStart = Math.Max(volume.ChapterStart, batchStart ?? volume.ChapterStart);
        var rangeEnd = Math.Min(volume.ChapterEnd, batchEnd ?? volume.ChapterEnd);
        if (rangeStart > rangeEnd)
        {
            return [];
        }

        var count = Math.Max(1, rangeEnd - rangeStart + 1);
        var prompt = BuildVolumeChaptersPrompt(
            volume, wordCountPerChapter, rangeStart, rangeEnd, count, existingChaptersContext, outlineMarkdown, skillMarkdown);
        var json = await CallOllamaJsonAsync(prompt, ct);
        return ParseVolumeChaptersFromJson(json, rangeStart, rangeEnd);
    }

    public IReadOnlyList<ChapterOllamaResult> ParseVolumeChaptersResponse(
        string rawText, VolumeOllamaResult volume, int rangeStart, int rangeEnd)
    {
        var text = StripCodeFences(rawText);
        var jsonText = ExtractJson(text) ?? TryExtractPartialJsonArray(text);
        if (jsonText is not null)
        {
            try
            {
                using var doc = JsonDocument.Parse(jsonText);
                var parsed = ParseVolumeChaptersFromJson(doc.RootElement.Clone(), rangeStart, rangeEnd);
                if (parsed.Count > 0)
                {
                    return parsed;
                }
            }
            catch (JsonException)
            {
                // fall through to loose parse
            }
        }

        return ParseVolumeChapterObjectsLoose(text, rangeStart, rangeEnd);
    }

    public async IAsyncEnumerable<string> StreamGenerateVolumeChaptersRawAsync(
        string outlineMarkdown, string skillMarkdown, VolumeOllamaResult volume, int wordCountPerChapter,
        int batchStart, int batchEnd, string? existingChaptersContext,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var count = Math.Max(1, batchEnd - batchStart + 1);
        var prompt = BuildVolumeChaptersPrompt(
            volume, wordCountPerChapter, batchStart, batchEnd, count, existingChaptersContext, outlineMarkdown, skillMarkdown);
        await foreach (var chunk in StreamTextAsync(prompt, ct, jsonMode: true))
        {
            yield return chunk;
        }
    }

    private static string BuildVolumeChaptersPrompt(
        VolumeOllamaResult volume,
        int wordCountPerChapter,
        int rangeStart,
        int rangeEnd,
        int count,
        string? existingChaptersContext,
        string outlineMarkdown,
        string skillMarkdown)
    {
        var existingContextBlock = string.IsNullOrWhiteSpace(existingChaptersContext)
            ? string.Empty
            : $"""

【衔接与卷规划约束（必须遵守）】：
{Truncate(existingChaptersContext, 4500)}
""";
        return $$"""
你是长篇小说分卷责编。请只为当前这一卷细化章节目录，不要写正文，不要提前完结全书。

只输出 JSON 数组。每个元素包含：
{
  "chapter_number": {{rangeStart}},
  "title": "章节标题",
  "description": "本章剧情概述、冲突、人物状态、结尾钩子"
}

当前卷：第 {{volume.VolumeNumber}} 卷《{{volume.Name}}》
本次必须输出：第 {{rangeStart}} 章到第 {{rangeEnd}} 章，共 {{count}} 章（chapter_number 必须连续为 {{rangeStart}}, {{rangeStart}}+1, …, {{rangeEnd}}）
每章目标正文：不少于 {{wordCountPerChapter}} 字
本卷主线：{{volume.MainPlot}}
本卷情绪线：{{volume.EmotionalArc}}
硬性要求：
1. title 必须是 4~16 字的文学性章节名（如「夜渡忘川」「祭坛异变」），禁止用「结尾」「开篇」「本章」等结构词，禁止把剧情摘要当标题
2. description 必须填写完整本章剧情概述（50~150字），每条记录必须同时包含 title 与 description，禁止拆成两条 JSON
3. 必须输出全部 {{count}} 章，不可省略、不可合并
4. 必须严格承接下方已有章节目录/正文，推进本卷主线
5. 每章 description 须写清与上一章的衔接点，但不要把「结尾钩子」单独写在 title 里
{{existingContextBlock}}

【全书大纲】：
{{Truncate(outlineMarkdown, 4500)}}

【写作指南】：
{{Truncate(skillMarkdown, 2500)}}
""";
    }

    private static List<ChapterOllamaResult> ParseVolumeChaptersFromJson(
        JsonElement json, int rangeStart, int rangeEnd)
    {
        var items = ToArrayItems(FindArray(json));
        var raw = new List<ChapterOllamaResult>();
        foreach (var item in items)
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                raw.Add(ParseChapterLine(item.GetString() ?? string.Empty, rangeStart + raw.Count));
                continue;
            }

            raw.Add(ParseVolumeChapterObject(item, rangeStart + raw.Count));
        }

        return CoalesceVolumeChapterFragments(raw, rangeStart)
            .Select(c => NovelChapterNormalizer.Normalize(c))
            .ToList();
    }

    private static ChapterOllamaResult ParseVolumeChapterObject(JsonElement item, int fallbackNumber)
    {
        var chapterNumber = TryGetInt(item,
            "chapter_number", "chapterNumber", "number", "no", "index", "序号", "章节序号", "第几章") ?? fallbackNumber;
        var title = ExtractChapterTitle(item);
        var description = ExtractChapterDescription(item);

        if (string.IsNullOrWhiteSpace(description))
        {
            description = ExtractChapterDescriptionFromUnknownFields(item, title);
        }

        return new ChapterOllamaResult(chapterNumber, title, description);
    }

    private static string ExtractChapterDescriptionFromUnknownFields(JsonElement item, string knownTitle)
    {
        if (item.ValueKind != JsonValueKind.Object) return string.Empty;

        string? best = null;
        var bestScore = 0;

        foreach (var prop in item.EnumerateObject())
        {
            var text = ReadLongTextProperty(prop.Value);
            if (string.IsNullOrWhiteSpace(text) || text.Length < 8) continue;

            if (IsLikelyChapterTitleField(prop.Name))
            {
                if (!string.Equals(text, knownTitle, StringComparison.Ordinal) && text.Length <= 24)
                {
                    continue;
                }
            }

            if (IsLikelyChapterDescriptionField(prop.Name))
            {
                return text;
            }

            if (IsLikelyChapterTitleField(prop.Name)) continue;
            if (string.Equals(text, knownTitle, StringComparison.Ordinal)) continue;

            var score = text.Length;
            if (prop.Name.Contains("desc", StringComparison.OrdinalIgnoreCase)
                || prop.Name.Contains("summary", StringComparison.OrdinalIgnoreCase)
                || prop.Name.Contains("plot", StringComparison.OrdinalIgnoreCase)
                || prop.Name.Contains("简介", StringComparison.OrdinalIgnoreCase)
                || prop.Name.Contains("概要", StringComparison.OrdinalIgnoreCase)
                || prop.Name.Contains("剧情", StringComparison.OrdinalIgnoreCase)
                || prop.Name.Contains("hook", StringComparison.OrdinalIgnoreCase))
            {
                score += 500;
            }

            if (score <= bestScore) continue;
            bestScore = score;
            best = text;
        }

        return best ?? string.Empty;
    }

    private static string ReadLongTextProperty(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                return value.GetString()?.Trim() ?? string.Empty;
            case JsonValueKind.Array:
            {
                var parts = new List<string>();
                foreach (var item in value.EnumerateArray())
                {
                    var text = ReadLongTextProperty(item);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        parts.Add(text);
                    }
                }

                return string.Join("\n", parts);
            }
            case JsonValueKind.Object:
            {
                foreach (var key in new[] { "description", "summary", "text", "content", "value" })
                {
                    if (!value.TryGetProperty(key, out var nested)) continue;
                    var text = ReadLongTextProperty(nested);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        return text;
                    }
                }

                return string.Empty;
            }
            default:
                return string.Empty;
        }
    }

    private static string ExtractChapterTitle(JsonElement item) =>
        FirstNonEmptyString(item, "title", "chapter_title", "chapterTitle", "标题", "章节标题", "name", "名称");

    private static string ExtractChapterDescription(JsonElement item) =>
        FirstNonEmptyString(
            item,
            "description", "summary", "outline", "plot", "plot_summary", "synopsis", "chapter_summary",
            "章节描述", "概要", "本章剧情概述", "本章简介", "章节简介", "简介", "剧情", "梗概", "剧情概述", "章节概要",
            "hook", "chapter_hook", "ending", "ending_hook", "结尾", "结尾钩子",
            "content", "desc");

    private static string FirstNonEmptyString(JsonElement el, params string[] keys)
    {
        if (el.ValueKind != JsonValueKind.Object) return string.Empty;

        foreach (var key in keys)
        {
            var value = ReadStringProperty(el, key);
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        }

        foreach (var prop in el.EnumerateObject())
        {
            foreach (var key in keys)
            {
                if (!string.Equals(prop.Name, key, StringComparison.OrdinalIgnoreCase)) continue;
                var value = ReadStringProperty(prop.Value);
                if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
            }
        }

        return string.Empty;
    }

    private static string? ReadStringProperty(JsonElement el, string key)
    {
        if (!el.TryGetProperty(key, out var v) || v.ValueKind == JsonValueKind.Null) return null;
        return ReadStringProperty(v);
    }

    private static string? ReadStringProperty(JsonElement v) =>
        v.ValueKind switch
        {
            JsonValueKind.String => v.GetString(),
            JsonValueKind.Number => v.ToString(),
            _ => null
        };

    private static bool IsLikelyChapterTitleField(string name)
    {
        ReadOnlySpan<string> keys = ["title", "chapter_title", "chapterTitle", "标题", "章节标题", "name", "名称"];
        foreach (var key in keys)
        {
            if (string.Equals(name, key, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static bool IsLikelyChapterDescriptionField(string name)
    {
        ReadOnlySpan<string> keys =
        [
            "description", "summary", "outline", "plot", "plot_summary", "synopsis", "chapter_summary", "content", "desc",
            "章节描述", "概要", "本章剧情概述", "本章简介", "章节简介", "简介", "剧情", "梗概", "剧情概述", "章节概要",
            "hook", "chapter_hook", "ending", "ending_hook", "结尾", "结尾钩子"
        ];
        foreach (var key in keys)
        {
            if (string.Equals(name, key, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>合并 AI 拆开的「仅标题」「仅简介」相邻条目。</summary>
    private static List<ChapterOllamaResult> CoalesceVolumeChapterFragments(
        IReadOnlyList<ChapterOllamaResult> raw,
        int rangeStart)
    {
        var merged = new List<ChapterOllamaResult>();
        foreach (var item in raw)
        {
            var title = item.Title?.Trim() ?? string.Empty;
            var description = item.Description?.Trim() ?? string.Empty;
            var hasTitle = !string.IsNullOrWhiteSpace(title);
            var hasDescription = !string.IsNullOrWhiteSpace(description);

            if (!hasTitle && hasDescription && merged.Count > 0)
            {
                var last = merged[^1];
                if (string.IsNullOrWhiteSpace(last.Description))
                {
                    merged[^1] = last with { Description = description };
                    continue;
                }
            }

            if (!hasTitle && !hasDescription)
            {
                continue;
            }

            merged.Add(item with { ChapterNumber = rangeStart + merged.Count });
        }

        for (var i = 0; i < merged.Count - 1; i++)
        {
            var current = merged[i];
            var next = merged[i + 1];
            if (!string.IsNullOrWhiteSpace(current.Title)
                && string.IsNullOrWhiteSpace(current.Description)
                && string.IsNullOrWhiteSpace(next.Title)
                && !string.IsNullOrWhiteSpace(next.Description))
            {
                merged[i] = current with { Description = next.Description };
                merged.RemoveAt(i + 1);
                i--;
            }
        }

        return merged;
    }

    private static List<ChapterOllamaResult> ParseVolumeChapterObjectsLoose(string text, int rangeStart, int rangeEnd)
    {
        var results = new List<ChapterOllamaResult>();
        var matches = Regex.Matches(
            text,
            @"\{[^{}]*""(?:title|chapter_title|标题)""[^{}]*\}",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);
        foreach (Match match in matches)
        {
            try
            {
                using var doc = JsonDocument.Parse(match.Value);
                var item = doc.RootElement;
                if (string.IsNullOrWhiteSpace(ExtractChapterTitle(item))
                    && string.IsNullOrWhiteSpace(ExtractChapterDescription(item)))
                {
                    continue;
                }

                results.Add(ParseVolumeChapterObject(item, rangeStart + results.Count));
            }
            catch (JsonException)
            {
                // skip malformed fragment
            }
        }

        return CoalesceVolumeChapterFragments(results, rangeStart)
            .Select(c => NovelChapterNormalizer.Normalize(c))
            .ToList();
    }

    private static string? TryExtractPartialJsonArray(string text)
    {
        var start = text.IndexOf('[');
        if (start < 0) return null;
        var slice = text[start..];
        var repaired = RepairUnclosedJson(slice);
        return IsValidJson(repaired) ? repaired : null;
    }

    public async Task<string> GenerateVolumeSkillAsync(
        string outlineMarkdown, VolumeOllamaResult volume, string volumeChaptersContent, CancellationToken ct)
    {
        var prompt = $$"""
你是长篇小说卷末责编。请根据本卷规划和已生成正文，提炼一份「卷级 SKILL」，供下一卷开篇和后续章节保持连续性。

输出 Markdown，包含：
1. 本卷剧情总结
2. 主角/核心角色状态变化
3. 重要伏笔与未解决问题
4. 世界观变化和规则更新
5. 下一卷衔接建议
6. 后续创作禁止偏离事项

【全书大纲】：
{{Truncate(outlineMarkdown, 3000)}}

【本卷】：第 {{volume.VolumeNumber}} 卷《{{volume.Name}}》
本卷主线：{{volume.MainPlot}}
本卷情绪线：{{volume.EmotionalArc}}

【本卷已生成内容摘要】：
{{Truncate(volumeChaptersContent, 8000)}}
""";
        return await CallOllamaTextAsync(prompt, ct);
    }

    public async Task<string> GenerateSkillFromKeywordsAsync(string keywords, CancellationToken ct)
    {
        var prompt = $"""
你是一位专业写作教练。用户输入了一些创作关键词/想法，请将其扩写为一份结构完整的「小说创作规范与节奏指南 (SKILL)」。

用户想法：{keywords}

请生成包含以下部分的 Markdown 格式 SKILL：
1. 风格基调（文风、视角、叙事节奏）
2. 开篇钩子策略（第 1 章第一句/第一场景的具体设计方向，强钩子类型选择）
3. 情节密度建议（每 500~800 字一个节拍，冲突频率、转折点分布）
4. 人物塑造规范（对话风格、行为逻辑）
5. 场景描写风格（环境嵌在动作里，服务情绪与悬念；新场景须 2~4 句锚定，禁止纯景物慢热与悬浮对白）
6. 节奏控制要点（钩中带景、禁止信息倾倒、换场先锚定、章末钩子规范）

{NovelProseConstraints.BookSkillAppendix}

直接输出 SKILL 正文，不要额外说明，不要 JSON 包裹。
""";

        return await CallOllamaTextAsync(prompt, ct);
    }

    public async Task<string> GenerateChapterSkillAsync(
        string outlineMarkdown, string baseSkillMarkdown,
        string allPreviousChapters, string currentChapterDescription,
        CancellationToken ct)
    {
        var outlinePreview = Truncate(outlineMarkdown, 2000);
        var skillPreview = Truncate(baseSkillMarkdown, 2000);
        var prevPreview = Truncate(allPreviousChapters, 4000);

        var prompt = $"""
你是一位写作质量监控专家。基于以下信息，生成一份「章节级创作规范 (Chapter SKILL)」，用于指导下一章的写作。

【小说大纲】：
{outlinePreview}

【基础写作指南】：
{skillPreview}

【已有章节内容】：
{prevPreview}

【当前/下一章描述】：
{currentChapterDescription}

请生成一份章节级 SKILL，包含：
1. 当前剧情状态与连贯性要点（上一章末 3 秒内的具体状态）
2. 人物状态与行为一致性约束
3. 需要延续/强化的写作风格元素
4. 下一章需要特别注意的情节逻辑
5. **开篇钩子设计**（第一句/第一场景：事件钩 + 场景锚定，钩子类型，300 字内核心疑问）
6. **场景锚定要点**（本章主要地点、氛围、切换时的铺垫句、须出现的感官细节）
7. **节拍序列**（3~6 个戏剧节拍 + 字数分配，每节拍推进什么）
8. **章末钩子**（具体未完成动作或危机，禁止空泛预告）
{NovelProseConstraints.ChapterSkillGenerationHint}

{NovelProseConstraints.BookSkillAppendix}

直接输出 Markdown，不要 JSON，不要额外说明。
""";

        return await CallOllamaTextAsync(prompt, ct);
    }

    public async Task<string> RefreshShortStorySkillAsync(
        string title,
        string overview,
        string outlineMarkdown,
        string currentSkillMarkdown,
        string? existingContent,
        string audienceLabel,
        CancellationToken ct)
    {
        var existingBlock = string.IsNullOrWhiteSpace(existingContent)
            ? string.Empty
            : $"""

【已有正文参考（润色阶段可对照强化 SKILL）】
{Truncate(existingContent, 2500)}
""";

        var prompt = $"""
你是一位短篇小说写作顾问。请基于以下信息，刷新并输出一份完整的「短篇小说写作 SKILL」（Markdown），用于指导本篇正文的生成与润色。

【作品标题】{title}
【创作概要】{Truncate(overview, 2000)}
【大纲】{Truncate(outlineMarkdown, 2000)}
【受众】{audienceLabel}
【当前 SKILL（保留有效部分并强化）】
{Truncate(currentSkillMarkdown, 3500)}
{existingBlock}

要求：
1. 这是**完整短篇小说**（单篇一体），不是分章长篇；禁止出现「下一章」「章末衔接下章」等多章表述。
2. 必须覆盖：开篇钩子（150 字内）、六步压缩结构、至少 2 次反转、爽点代入感、去 AI 味约束。
3. 直接输出完整 SKILL Markdown，不要 JSON，不要额外说明。

{ShortStorySkillDefaults.HardConstraintsAppendix}
""";

        var refreshed = await CallOllamaTextAsync(prompt, ct);
        return ShortStorySkillDefaults.EnsureConstraints(refreshed);
    }

    public async IAsyncEnumerable<string> GenerateChapterContentAsync(
        int chapterNumber, string chapterTitle, string chapterDescription,
        string outlineMarkdown, string skillMarkdown, string? chapterSkillMarkdown,
        string charactersJson, string continuityContext, int wordCountTarget,
        int audienceGender,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var outlinePreview = Truncate(outlineMarkdown, 3000);
        var skillPreview = Truncate(skillMarkdown, 3000);
        var chapterSkillPreview = string.IsNullOrWhiteSpace(chapterSkillMarkdown)
                                  || chapterSkillMarkdown.StartsWith("(无", StringComparison.Ordinal)
            ? "（本章暂无专属 SKILL，请严格遵循全书写作指南与下方行文硬约束。）"
            : Truncate(chapterSkillMarkdown, 2000);

        var prompt = $"""
你是一位专业小说作家。请按照以下要求创作小说第 {chapterNumber} 章。

【章节标题】{chapterTitle}
【章节描述】{chapterDescription}

【小说大纲参考】：
{outlinePreview}

【写作风格指南（全书 SKILL）】：
{skillPreview}

【本章专属 SKILL】：
{chapterSkillPreview}

【连续性上下文：上一章 SKILL / 上一卷 SKILL / 前文摘要】：
{Truncate(continuityContext, 5000)}

【角色设定】：
{charactersJson}

{NovelProseConstraints.BuildChapterGenerationBlock(audienceGender)}

{NovelProseConstraints.BuildOpeningHint(chapterNumber)}

要求：
1. 严格遵循写作指南中的风格和技巧，并优先遵守上方「场景锚定」「开篇钩子」与「正文节奏」硬约束。
2. 主要人物必须与【角色设定】中的主角、核心配角、反派阵营保持关系连续；可以新增临时人物，但新人物必须服务于主角线或当前卷冲突。
3. 本章目标字数不少于 {wordCountTarget} 字，不要用摘要代替正文；展开场景、环境、心理、行动、对话、冲突，但**每段必须推进情节**，禁止为凑字数而堆砌无功能景物。
4. 叙事按时间线线性推进，段与段之间要有可见因果衔接与空间锚点，禁止靠「不是…而是…」等关联词制造转折。
5. 只输出小说正文，不要输出分析、提纲、创作说明、模型思考或 <think> 内容。
""";

        var resolved = await ResolveWritingAsync(ct);
        await foreach (var chunk in resolved.Client.StreamAsync(prompt, ct, resolved.ModelName))
        {
            yield return chunk;
        }
    }

    public async IAsyncEnumerable<string> GenerateShortStoryContentAsync(
        string title,
        string overview,
        string? genre,
        string audienceLabel,
        string? contentTags,
        string skillMarkdown,
        int maxWordCount,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var prompt = BuildShortStoryContentPrompt(
            title, overview, genre, audienceLabel, contentTags, skillMarkdown, maxWordCount);
        var maxTokens = ShortStorySkillDefaults.EstimateCompletionTokens(maxWordCount);

        var resolved = await ResolveWritingAsync(ct);
        await foreach (var chunk in resolved.Client.StreamAsync(
            prompt, ct, resolved.ModelName, maxTokens: maxTokens))
        {
            yield return chunk;
        }
    }

    public string BuildShortStoryContentPrompt(
        string title,
        string overview,
        string? genre,
        string audienceLabel,
        string? contentTags,
        string skillMarkdown,
        int maxWordCount)
    {
        var skillPreview = Truncate(skillMarkdown, 6000);
        var (minWords, targetWords, hardMax) = ShortStorySkillDefaults.ResolveWordBudget(maxWordCount);
        return $"""
你是一位专业短篇小说作家。请根据以下信息创作一篇完整的短篇小说。

【标题】{title}
【概要】{overview}
【题材】{genre ?? "未指定"}
【受众】{audienceLabel}
【标签】{contentTags ?? "无"}

【短篇写作 SKILL】
{skillPreview}

{NovelProseConstraints.BuildChapterGenerationBlock(ResolveAudienceGenderFromLabel(audienceLabel))}

{ShortStorySkillDefaults.GenerationPromptBlock}

要求：
1. 这是一篇完整短篇小说，不是章节摘要或提纲。
2. 严格遵循 SKILL 中的短篇原则与六步压缩结构：强钩子开篇 → 快铺背景 → 冲突升级 → 中段反转 → 高潮大反转 → 收束结局。
3. 开篇 150 字内抛出核心冲突与强钩子；全文至少 2 次有效反转；结尾收束主题，避免开放式烂尾。
4. **目标字数约 {targetWords} 字**（按非空白字符计）。全文必须不少于 {minWords} 字，且不得超过 {hardMax} 字。用足够的场景、对话、动作与心理细节把故事写满目标篇幅，禁止写成一千字左右的短摘要。
5. 只输出小说正文，禁止输出思考过程、分析、提纲、创作说明、润色说明或「润色后正文」等标记。
6. 不要使用 markdown 标题、代码块或 XML/HTML 标签包裹正文。
""";
    }

    public async IAsyncEnumerable<string> ExpandShortStoryContentAsync(
        string draft,
        string title,
        string overview,
        string skillMarkdown,
        int maxWordCount,
        int currentWordCount,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var (prompt, _) = ShortStorySkillDefaults.BuildExpandPrompt(
            draft, title, overview, skillMarkdown, maxWordCount, currentWordCount);
        var need = Math.Max(0, ShortStorySkillDefaults.ResolveWordBudget(maxWordCount).MinWords - currentWordCount);
        var maxTokens = ShortStorySkillDefaults.EstimateCompletionTokens(Math.Max(need + 500, maxWordCount / 2));
        var resolved = await ResolveWritingAsync(ct);
        await foreach (var chunk in resolved.Client.StreamAsync(
            prompt, ct, resolved.ModelName, maxTokens: maxTokens))
        {
            yield return chunk;
        }
    }

    /// <summary>短篇扩写：返回 Prompt、是否续写拼接、max_tokens，并由调用方流式消费。</summary>
    public (string Prompt, bool AppendContinuation, int MaxTokens) PrepareShortStoryExpand(
        string draft,
        string title,
        string overview,
        string skillMarkdown,
        int maxWordCount,
        int currentWordCount)
    {
        var (prompt, append) = ShortStorySkillDefaults.BuildExpandPrompt(
            draft, title, overview, skillMarkdown, maxWordCount, currentWordCount);
        var need = Math.Max(0, ShortStorySkillDefaults.ResolveWordBudget(maxWordCount).MinWords - currentWordCount);
        var maxTokens = ShortStorySkillDefaults.EstimateCompletionTokens(
            append ? Math.Max(need + 800, 4000) : maxWordCount);
        return (prompt, append, maxTokens);
    }

    public async IAsyncEnumerable<string> StreamWritingPromptAsync(
        string prompt,
        int? maxTokens,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var resolved = await ResolveWritingAsync(ct);
        await foreach (var chunk in resolved.Client.StreamAsync(
            prompt, ct, resolved.ModelName, maxTokens: maxTokens))
        {
            yield return chunk;
        }
    }

    public async Task<CreativeFrameworkOllamaResult> GenerateCreativeFrameworkAsync(
        string analysisMarkdown, string userDescription, string creativeBrief,
        int chapterCount, int wordCountPerChapter, int audienceGender, CancellationToken ct)
    {
        var prompt = BuildCreativeFrameworkPrompt(
            analysisMarkdown, userDescription, creativeBrief, chapterCount, wordCountPerChapter, audienceGender);

        var json = await CallOllamaJsonAsync(prompt, ct);
        var chapters = new List<ChapterOllamaResult>();
        if (json.ValueKind == JsonValueKind.Object && json.TryGetProperty("chapters", out var chs))
        {
            var array = FindArray(chs);
            if (array.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in array.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    chapters.Add(new ChapterOllamaResult(
                        item.TryGetProperty("chapter_number", out var no) ? no.GetInt32() : chapters.Count + 1,
                        GetString(item, "title"),
                        GetString(item, "description")));
                }
            }
        }

        return new CreativeFrameworkOllamaResult(
            GetString(json, "outline_markdown"),
            GetString(json, "worldbuilding_markdown"),
            GetString(json, "character_markdown"),
            GetString(json, "framework_markdown"),
            chapters,
            GetString(json, "new_title"));
    }

    public async IAsyncEnumerable<string> StreamCreativeFrameworkRawAsync(
        string analysisMarkdown, string userDescription, string creativeBrief,
        int chapterCount, int wordCountPerChapter, int audienceGender,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var prompt = BuildCreativeFrameworkPrompt(
            analysisMarkdown, userDescription, creativeBrief, chapterCount, wordCountPerChapter, audienceGender);
        await foreach (var chunk in StreamTextAsync(prompt, ct, jsonMode: false))
        {
            yield return chunk;
        }
    }

    public CreativeFrameworkOllamaResult ParseCreativeFrameworkResponse(string rawText, int chapterCount)
    {
        var text = StripCodeFences(rawText);
        var jsonStr = ExtractJson(text) ?? text;
        using var doc = JsonDocument.Parse(jsonStr);
        var json = doc.RootElement.Clone();
        var chapters = new List<ChapterOllamaResult>();
        if (json.ValueKind == JsonValueKind.Object && json.TryGetProperty("chapters", out var chs))
        {
            var array = FindArray(chs);
            if (array.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in array.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    chapters.Add(new ChapterOllamaResult(
                        item.TryGetProperty("chapter_number", out var no) ? no.GetInt32() : chapters.Count + 1,
                        GetString(item, "title"),
                        GetString(item, "description")));
                }
            }
        }

        return new CreativeFrameworkOllamaResult(
            GetString(json, "outline_markdown"),
            GetString(json, "worldbuilding_markdown"),
            GetString(json, "character_markdown"),
            GetString(json, "framework_markdown"),
            chapters.Take(chapterCount).ToList(),
            GetString(json, "new_title"));
    }

    public async IAsyncEnumerable<string> StreamGenerateCharactersRawAsync(
        string outlineMarkdown, string skillMarkdown,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var outlinePreview = Truncate(outlineMarkdown, 4000);
        var skillPreview = Truncate(skillMarkdown, 3000);
        var prompt = $"""
根据以下小说大纲和写作指南，为这部小说设计主要角色。

输出一个 JSON 数组（不要 markdown 代码块标记），每个元素包含：
- name: 角色名
- alias: 别名/绰号（可选）
- role: 角色定位（主角/反派/重要配角/配角）
- description: 角色简介（100~200字）
- personality: 性格特点（50~100字）
- backstory: 背景故事（100~200字）
- appearance: 外貌描写（50~100字）
- goal: 角色目标/动机（50~100字）
- sort_order: 排序（数字，主角为1）

建议角色数量：5~12个，涵盖主角、反派、重要配角。

【大纲】：
{outlinePreview}

【写作指南】：
{skillPreview}
""";
        await foreach (var chunk in StreamTextAsync(prompt, ct, jsonMode: false))
        {
            yield return chunk;
        }
    }

    public async IAsyncEnumerable<string> StreamSuggestShortStoryTopicsRawAsync(
        string material, int count, int audienceGender, string? genreHint,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var prompt = BuildSuggestShortStoryTopicsPrompt(material, count, audienceGender, genreHint);
        await foreach (var chunk in StreamTextAsync(prompt, ct, jsonMode: true))
        {
            yield return chunk;
        }
    }

    public IReadOnlyList<ShortStoryBatchTopicInput> ParseSuggestShortStoryTopicsResponse(string rawText)
    {
        var text = StripCodeFences(rawText);
        var jsonStr = ExtractJson(text) ?? text.Trim();
        if (string.IsNullOrWhiteSpace(jsonStr))
            return [];

        using var doc = JsonDocument.Parse(jsonStr);
        var root = doc.RootElement;
        JsonElement array;
        if (root.ValueKind == JsonValueKind.Array)
            array = root;
        else if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("topics", out var topics))
            array = FindArray(topics);
        else
            return [];

        if (array.ValueKind != JsonValueKind.Array)
            return [];

        var result = new List<ShortStoryBatchTopicInput>();
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            var title = GetString(item, "title");
            var overview = GetString(item, "overview");
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(overview)) continue;
            result.Add(new ShortStoryBatchTopicInput(
                title.Trim(),
                overview.Trim(),
                NullIfEmpty(GetString(item, "genre")),
                NullIfEmpty(GetString(item, "tags"))));
        }
        return result;
    }

    public async Task<ChapterAnalysisOllamaResult> AnalyzeChapterAsync(
        string chapterContent, int chapterNumber, string existingCharactersSummary, CancellationToken ct)
    {
        var prompt = BuildAnalyzeChapterPrompt(chapterContent, chapterNumber, existingCharactersSummary);
        var json = await CallOllamaJsonAsync(prompt, ct);
        return ParseChapterAnalysisJson(json);
    }

    public async IAsyncEnumerable<string> StreamAnalyzeChapterRawAsync(
        string chapterContent, int chapterNumber, string existingCharactersSummary,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var prompt = BuildAnalyzeChapterPrompt(chapterContent, chapterNumber, existingCharactersSummary);
        await foreach (var chunk in StreamTextAsync(prompt, ct, jsonMode: true))
        {
            yield return chunk;
        }
    }

    public ChapterAnalysisOllamaResult ParseChapterAnalysisResponse(string rawText)
    {
        var json = ParseJsonElementFromRaw(rawText);
        return ParseChapterAnalysisJson(json);
    }

    public async Task<IReadOnlyList<CharacterProfileOllamaResult>> MergeCharactersAsync(
        IReadOnlyList<CharacterProfileOllamaResult> existingProfiles,
        IReadOnlyList<CharacterProfileOllamaResult> newProfiles,
        CancellationToken ct)
    {
        if (newProfiles.Count == 0) return existingProfiles;
        if (existingProfiles.Count == 0) return newProfiles;

        var prompt = BuildMergeCharactersPrompt(existingProfiles, newProfiles);
        var json = await CallOllamaJsonAsync(prompt, ct);
        return ParseCharacterProfiles(json);
    }

    public async IAsyncEnumerable<string> StreamMergeCharactersRawAsync(
        IReadOnlyList<CharacterProfileOllamaResult> existingProfiles,
        IReadOnlyList<CharacterProfileOllamaResult> newProfiles,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        if (newProfiles.Count == 0) yield break;

        var prompt = BuildMergeCharactersPrompt(existingProfiles, newProfiles);
        await foreach (var chunk in StreamTextAsync(prompt, ct, jsonMode: true))
        {
            yield return chunk;
        }
    }

    public IReadOnlyList<CharacterProfileOllamaResult> ParseMergeCharactersResponse(string rawText)
    {
        var json = ParseJsonElementFromRaw(rawText);
        return ParseCharacterProfiles(json);
    }

    public async Task<IReadOnlyList<CharacterProfileOllamaResult>> ReconcileCharactersFromContentAsync(
        IReadOnlyList<CharacterProfileOllamaResult> existingProfiles,
        IReadOnlyList<CharacterProfileOllamaResult> contentProfiles,
        IReadOnlyList<(int ChapterNumber, string Summary, IReadOnlyList<string> CharacterNames)> chapterEvidence,
        CancellationToken ct)
    {
        if (contentProfiles.Count == 0 && chapterEvidence.Count == 0)
        {
            return existingProfiles;
        }

        var prompt = BuildReconcileCharactersPrompt(existingProfiles, contentProfiles, chapterEvidence);
        try
        {
            var json = await CallOllamaJsonAsync(prompt, ct);
            var reconciled = ParseCharacterProfiles(json);
            if (reconciled.Count > 0)
            {
                return reconciled;
            }

            _logger.LogWarning("Reconcile characters returned empty list, applying local fallback");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Reconcile characters LLM call failed, applying local fallback");
        }

        return LocalReconcileCharacterProfiles(existingProfiles, contentProfiles);
    }

    public async Task<SynthesizeReferenceOllamaResult> SynthesizeReferenceAsync(
        IReadOnlyList<(int ChapterNumber, string Summary)> chapterSummaries,
        string characterMdContents,
        string userDescription,
        CancellationToken ct)
    {
        var prompt = BuildSynthesizeReferencePrompt(chapterSummaries, characterMdContents, userDescription);
        var json = await CallOllamaJsonAsync(prompt, ct);
        return BuildSynthesizeReferenceResult(json);
    }

    public async IAsyncEnumerable<string> StreamSynthesizeReferenceRawAsync(
        IReadOnlyList<(int ChapterNumber, string Summary)> chapterSummaries,
        string characterMdContents,
        string userDescription,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var prompt = BuildSynthesizeReferencePrompt(chapterSummaries, characterMdContents, userDescription);
        await foreach (var chunk in StreamTextAsync(prompt, ct, jsonMode: true))
        {
            yield return chunk;
        }
    }

    public SynthesizeReferenceOllamaResult ParseSynthesizeReferenceResponse(string rawText)
    {
        var json = ParseJsonElementFromRaw(rawText);
        return BuildSynthesizeReferenceResult(json);
    }

    private static string BuildAnalyzeChapterPrompt(
        string chapterContent, int chapterNumber, string existingCharactersSummary)
    {
        var contentPreview = Truncate(chapterContent, 6000);
        return $$"""
你是小说编辑。请分析以下章节内容，提取本章概要与出场/更新的人物档案。

只输出 JSON 对象，不要 markdown 代码块：
{
  "summary": "本章概要 150~300 字",
  "characters": [
    {
      "name": "人物名",
      "alias": "别名",
      "role": "主角/反派/配角",
      "description": "简介",
      "personality": "性格",
      "backstory": "背景",
      "appearance": "外貌",
      "goal": "动机",
      "speaking_style": "说话习惯",
      "habitual_actions": "习惯性动作",
      "relationships": "人际关系",
      "plot_state": "截至本章的剧情状态",
      "sort_order": 1
    }
  ]
}

【已有人物档案摘要】：
{{Truncate(existingCharactersSummary, 3000)}}

【第 {{chapterNumber}} 章内容】：
{{contentPreview}}
""";
    }

    private static string BuildMergeCharactersPrompt(
        IReadOnlyList<CharacterProfileOllamaResult> existingProfiles,
        IReadOnlyList<CharacterProfileOllamaResult> newProfiles)
    {
        var existingJson = JsonSerializer.Serialize(existingProfiles.Take(30));
        var newJson = JsonSerializer.Serialize(newProfiles.Take(30));
        return $"""
你是小说人物档案管理员。请将【新章节人物】合并进【已有人物库】，同名人物合并为一条，plot_state 取最新，其他字段综合补充。

只输出 JSON 数组，不要 markdown 代码块。每个元素字段：
name, alias, role, description, personality, backstory, appearance, goal,
speaking_style, habitual_actions, relationships, plot_state, sort_order

【已有人物库】：
{Truncate(existingJson, 5000)}

【新章节人物】：
{Truncate(newJson, 5000)}
""";
    }

    private static string BuildReconcileCharactersPrompt(
        IReadOnlyList<CharacterProfileOllamaResult> existingProfiles,
        IReadOnlyList<CharacterProfileOllamaResult> contentProfiles,
        IReadOnlyList<(int ChapterNumber, string Summary, IReadOnlyList<string> CharacterNames)> chapterEvidence)
    {
        var existingJson = JsonSerializer.Serialize(existingProfiles.Take(40));
        var contentJson = JsonSerializer.Serialize(contentProfiles.Take(60));
        var evidenceText = string.Join("\n", chapterEvidence.Take(40).Select(e =>
            $"第{e.ChapterNumber}章：{Truncate(e.Summary, 200)} | 出场：{string.Join("、", e.CharacterNames.Take(12))}"));
        return $"""
你是小说人物库管理员。初始人物库只是创书时的参考，请以【已生成正文提取的人物】为准，校准整个人物库。

任务：
1. 删除在已生成正文中从未出场、且无法从章节证据推断会登场的人物。
2. 保留并更新正文中已出场人物的档案（plot_state 取最新，其他字段综合正文补充）。
3. 补充正文中新出现但人物库缺失的人物。
4. 同名/别名指同一人的条目合并为一条。

只输出 JSON 数组，不要 markdown 代码块。每个元素字段：
name, alias, role, description, personality, backstory, appearance, goal,
speaking_style, habitual_actions, relationships, plot_state, sort_order

【当前人物库（可能含过时条目）】：
{Truncate(existingJson, 5000)}

【正文逐章提取的人物档案（优先信任）】：
{Truncate(contentJson, 6000)}

【章节出场证据】：
{Truncate(evidenceText, 4000)}
""";
    }

    private static List<CharacterProfileOllamaResult> LocalReconcileCharacterProfiles(
        IReadOnlyList<CharacterProfileOllamaResult> existingProfiles,
        IReadOnlyList<CharacterProfileOllamaResult> contentProfiles)
    {
        if (contentProfiles.Count == 0)
        {
            return existingProfiles.ToList();
        }

        var contentNames = contentProfiles
            .Select(p => p.Name)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var keptExisting = existingProfiles
            .Where(p => contentNames.Contains(p.Name))
            .ToList();

        return LocalMergeCharacterProfilesStatic(keptExisting, contentProfiles);
    }

    private static List<CharacterProfileOllamaResult> LocalMergeCharacterProfilesStatic(
        IReadOnlyList<CharacterProfileOllamaResult> existing,
        IReadOnlyList<CharacterProfileOllamaResult> incoming)
    {
        var index = new Dictionary<string, CharacterProfileOllamaResult>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in existing)
        {
            index[profile.Name] = profile;
        }

        foreach (var profile in incoming)
        {
            if (index.TryGetValue(profile.Name, out var prior))
            {
                index[profile.Name] = prior with
                {
                    Alias = prior.Alias ?? profile.Alias,
                    Role = string.IsNullOrWhiteSpace(profile.Role) ? prior.Role : profile.Role,
                    Description = PreferNonEmpty(profile.Description, prior.Description),
                    Personality = PreferNonEmpty(profile.Personality, prior.Personality),
                    Backstory = PreferNonEmpty(profile.Backstory, prior.Backstory),
                    Appearance = PreferNonEmpty(profile.Appearance, prior.Appearance),
                    Goal = PreferNonEmpty(profile.Goal, prior.Goal),
                    SpeakingStyle = PreferNonEmpty(profile.SpeakingStyle, prior.SpeakingStyle),
                    HabitualActions = PreferNonEmpty(profile.HabitualActions, prior.HabitualActions),
                    Relationships = PreferNonEmpty(profile.Relationships, prior.Relationships),
                    PlotState = PreferNonEmpty(profile.PlotState, prior.PlotState),
                    SortOrder = profile.SortOrder > 0 ? profile.SortOrder : prior.SortOrder
                };
            }
            else
            {
                index[profile.Name] = profile;
            }
        }

        return index.Values
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string PreferNonEmpty(string preferred, string fallback)
        => string.IsNullOrWhiteSpace(preferred) ? fallback : preferred;

    private static string BuildSynthesizeReferencePrompt(
        IReadOnlyList<(int ChapterNumber, string Summary)> chapterSummaries,
        string characterMdContents,
        string userDescription)
    {
        var summariesText = string.Join("\n", chapterSummaries.Select(s => $"第{s.ChapterNumber}章：{s.Summary}"));
        return $$"""
你是资深网文策划。基于【章节概要采样】和【人物库】，推理全书世界观与大纲。

只输出 JSON 对象：
{
  "book_outline": "全书大纲 600~1000字",
  "worldbuilding": "世界观 500~900字",
  "style_features": "文风特征 500~900字",
  "plot_pacing": "情节节奏 500~900字",
  "style_analysis": "综合文风 300~500字",
  "structure_analysis": "结构分析 300~500字"
}

【用户创作需求】：
{{userDescription}}

【章节概要采样】：
{{Truncate(summariesText, 8000)}}

【人物库】：
{{Truncate(characterMdContents, 6000)}}
""";
    }

    private ChapterAnalysisOllamaResult ParseChapterAnalysisJson(JsonElement json)
    {
        var characters = ParseCharacterProfiles(json);
        return new ChapterAnalysisOllamaResult(GetString(json, "summary"), characters);
    }

    private SynthesizeReferenceOllamaResult BuildSynthesizeReferenceResult(JsonElement json)
    {
        var bookOutline = GetString(json, "book_outline");
        var worldbuilding = GetString(json, "worldbuilding");
        var styleFeatures = GetString(json, "style_features");
        var plotPacing = GetString(json, "plot_pacing");
        var style = GetString(json, "style_analysis");
        var structure = GetString(json, "structure_analysis");

        var analysisMarkdown = $"""
# 范本小说结构化解析文档

## 全书大纲
{bookOutline}

## 世界观设定
{worldbuilding}

## 文风特征
{styleFeatures}

## 情节节奏
{plotPacing}

## 综合文风分析
{style}

## 综合结构分析
{structure}
""";

        var outline = $"""
# 范本结构提取：全书大纲

{bookOutline}

## 可复用叙事结构
{structure}
""";

        var skill = $"""
# 范本文风与创作约束 SKILL

## 文风特征
{styleFeatures}

## 节奏控制
{plotPacing}

## 结构分析
{structure}

## 后续创作要求
- 学习范本的结构、节奏和表达倾向，但不得复刻范本具体人物、桥段和原句。

{NovelProseConstraints.BookSkillAppendix}
""";

        return new SynthesizeReferenceOllamaResult(outline, worldbuilding, analysisMarkdown, skill, style, structure);
    }

    private JsonElement ParseJsonElementFromRaw(string rawText)
    {
        var text = StripCodeFences(rawText);
        var json = ExtractJson(text);
        if (json is null)
        {
            _logger.LogError("LLM returned non-JSON. Raw response ({Len} chars):\n{Text}",
                text.Length, text[..Math.Min(text.Length, 2000)]);
            throw new InvalidOperationException($"LLM 返回了无效的 JSON 格式 (长度 {text.Length})。请检查模型是否正常工作。");
        }

        try
        {
            return JsonDocument.Parse(json).RootElement.Clone();
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Failed to parse JSON from streamed response");
            throw new InvalidOperationException("LLM 返回了无效的 JSON 格式。请检查模型是否正常工作。");
        }
    }

    private List<CharacterProfileOllamaResult> ParseCharacterProfiles(JsonElement json)
    {
        var list = new List<CharacterProfileOllamaResult>();
        JsonElement array;

        if (json.ValueKind == JsonValueKind.Array)
        {
            array = json;
        }
        else if (json.ValueKind == JsonValueKind.Object)
        {
            if (json.TryGetProperty("characters", out var chars))
            {
                array = FindArray(chars);
            }
            else if (json.TryGetProperty("summary", out _))
            {
                array = FindArray(json);
            }
            else if (TryParseCharacterProfileItem(json, list.Count + 1) is { } single)
            {
                list.Add(single);
                return list;
            }
            else
            {
                array = FindArray(json);
            }
        }
        else
        {
            return list;
        }

        if (array.ValueKind == JsonValueKind.Object
            && TryParseCharacterProfileItem(array, list.Count + 1) is { } lone)
        {
            list.Add(lone);
            return list;
        }

        if (array.ValueKind != JsonValueKind.Array) return list;

        foreach (var item in array.EnumerateArray())
        {
            if (TryParseCharacterProfileItem(item, list.Count + 1) is { } profile)
            {
                list.Add(profile);
            }
        }
        return list;
    }

    private CharacterProfileOllamaResult? TryParseCharacterProfileItem(JsonElement item, int defaultSortOrder)
    {
        if (item.ValueKind != JsonValueKind.Object) return null;

        var name = FirstString(item, "name", "Name", "人物名", "角色名", "姓名");
        if (string.IsNullOrWhiteSpace(name)) return null;

        var description = FirstString(item, "description", "Description", "简介");
        var personality = FirstString(item, "personality", "Personality", "性格");
        var plotState = FirstString(item, "plot_state", "plotState", "PlotState", "剧情状态");
        var role = FirstString(item, "role", "Role", "角色", "角色定位", "character_role", "type", "定位");
        if (string.IsNullOrWhiteSpace(role))
        {
            role = InferCharacterRole(description, personality, plotState) ?? string.Empty;
        }

        return new CharacterProfileOllamaResult(
            name,
            FirstNullableString(item, "alias", "Alias", "别名"),
            role,
            description,
            personality,
            FirstString(item, "backstory", "Backstory", "背景", "back_story"),
            FirstString(item, "appearance", "Appearance", "外貌"),
            FirstString(item, "goal", "Goal", "动机", "目标"),
            FirstString(item, "speaking_style", "speakingStyle", "SpeakingStyle", "说话习惯"),
            FirstString(item, "habitual_actions", "habitualActions", "HabitualActions", "习惯性动作"),
            FirstString(item, "relationships", "Relationships", "人际关系"),
            plotState,
            TryGetInt(item, "sort_order", "sortOrder", "SortOrder") ?? defaultSortOrder);
    }

    public async Task<string> CheckChapterConsistencyAsync(
        string outlineMarkdown, string worldbuildingMarkdown, string charactersMarkdown,
        string previousChapters, string chapterContent, CancellationToken ct)
    {
        var prompt = $"""
你是小说一致性审校。请检查【待检查章节】是否违背既定大纲、世界观规则、角色性格和前文连续性。

输出 Markdown 报告，必须包含：
- 结论：通过/需修正
- 世界观一致性
- 角色一致性
- 情节连续性
- 需要修正的问题清单
- 可直接用于修订的建议

【全书大纲】：
{Truncate(outlineMarkdown, 3000)}

【世界观】：
{Truncate(worldbuildingMarkdown, 2500)}

【角色设定】：
{Truncate(charactersMarkdown, 2500)}

【前文摘要】：
{Truncate(previousChapters, 2500)}

【待检查章节】：
{Truncate(chapterContent, 5000)}
""";
        return await CallOllamaTextAsync(prompt, ct);
    }

    public async Task<string> PolishChapterAsync(
        string chapterContent, string skillMarkdown, string consistencyReport,
        int minWordCount, string? polishInstruction, CancellationToken ct)
    {
        var prompt = $"""
你是资深小说润色编辑。请在不改变核心剧情和角色动机的前提下，润色下面章节，降低机械感和 AI 味，强化场景沉浸感、开篇吸引力与正文紧凑度。

要求：
1. 保留章节主要事件、人物关系和伏笔。
2. 强化场景锚定、感官细节、动作链、情绪递进和自然对话；补足缺地点感的生硬切入。
3. 避免模板化总结、过度解释、口号式表达。
4. 润色后正文不少于 {minWordCount} 字。
5. 若开篇 200 字无场景信息或直接硬切对话，补足嵌在动作里的环境/感官细节；禁止改成纯景物慢热。
6. 删减无情节功能的寒暄，确保节奏紧凑，但保留服务情绪/悬念的场景描写。
7. 只输出润色后的小说正文，不要解释。
{NovelProseConstraints.PolishPromptBlock}

{NovelProseConstraints.ChapterGenerationPromptBlock}

【额外润色要求】：
{polishInstruction ?? "无"}

【写作风格指南】：
{Truncate(skillMarkdown, 3500)}

【一致性检查报告】：
{Truncate(consistencyReport, 2500)}

【原章节正文】：
{chapterContent}
""";
        return await CallOllamaTextAsync(prompt, ct);
    }

    public async Task<string> PolishShortStoryAsync(
        string content,
        string skillMarkdown,
        int maxWordCount,
        int referenceWordCount,
        string? polishInstruction,
        CancellationToken ct)
    {
        var prompt = ShortStorySkillDefaults.BuildPolishPrompt(
            content, skillMarkdown, maxWordCount, referenceWordCount, polishInstruction);
        return await CallOllamaTextAsync(prompt, ct);
    }

    public async Task<IReadOnlyList<TypoOllamaResult>> DetectTyposAsync(string chapterContent, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(chapterContent))
            return Array.Empty<TypoOllamaResult>();

        var prompt = $$"""
你是中文校对编辑。请检查下面小说正文中的错别字、用字错误、同音误写和明显笔误。
要求：
1. 只标注确实错误的字词，不要改文风，不要润色，不要改标点风格。
2. original 必须是正文中逐字可找到的原文片段。
3. suggestion 是替换后的正确写法，长度应与 original 相近（通常 1–6 个汉字）。
4. context 是包含错字的原文短句（15–40 字），便于定位。
5. 若无明显错别字，返回空数组。

只输出 JSON，格式：
{
  "typos": [
    {
      "original": "错误写法",
      "suggestion": "正确写法",
      "reason": "简要说明",
      "context": "包含错字的原文短句"
    }
  ]
}

【章节正文】：
{{chapterContent}}
""";

        JsonElement json;
        try
        {
            json = await CallOllamaJsonAsync(prompt, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Typo detection JSON parse failed");
            return Array.Empty<TypoOllamaResult>();
        }

        if (!json.TryGetProperty("typos", out var typos) || typos.ValueKind != JsonValueKind.Array)
            return Array.Empty<TypoOllamaResult>();

        var results = new List<TypoOllamaResult>();
        foreach (var item in typos.EnumerateArray())
        {
            var original = FirstString(item, "original", "wrong", "error", "typo");
            var suggestion = FirstString(item, "suggestion", "correct", "replacement", "fix");
            if (string.IsNullOrWhiteSpace(original) || string.IsNullOrWhiteSpace(suggestion)) continue;
            if (string.Equals(original, suggestion, StringComparison.Ordinal)) continue;
            if (!chapterContent.Contains(original, StringComparison.Ordinal)) continue;

            results.Add(new TypoOllamaResult(
                original.Trim(),
                suggestion.Trim(),
                FirstString(item, "reason", "explanation", "note"),
                FirstString(item, "context", "context_snippet", "snippet")));
        }

        return results;
    }

    public async Task<IReadOnlyDictionary<string, SensitiveWordReplacementSuggestion>> SuggestSensitiveWordReplacementsAsync(
        string chapterContent,
        IReadOnlyList<SensitiveWordHitItem> hits,
        IReadOnlyDictionary<string, string> presetReplacements,
        CancellationToken ct,
        Func<string, Task>? onStreamChunk = null)
    {
        if (string.IsNullOrWhiteSpace(chapterContent) || hits.Count == 0)
            return new Dictionary<string, SensitiveWordReplacementSuggestion>();

        var uniqueWords = hits
            .Select(h => h.CanonicalWord ?? h.Word)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var hitLines = hits
            .GroupBy(h => h.CanonicalWord ?? h.Word, StringComparer.Ordinal)
            .Select(g =>
            {
                var sample = g.First();
                var display = g.Select(x => x.Word).Distinct(StringComparer.Ordinal);
                var preset = presetReplacements.TryGetValue(g.Key, out var p) ? p : "(无预设)";
                return $"- {string.Join("/", display)}（{sample.CategoryName}，参考替换：{preset}）上下文：{sample.ContextSnippet}";
            });

        var prompt = $$"""
你是网络小说合规编辑。下面章节正文中命中了敏感词，请为每个敏感词给出适合小说叙述的替换写法。
要求：
1. 领导人/伟人姓名优先改为模糊称谓，如「教员」「老首长」「某位伟人」「邓公」等，保持历史小说语感。
2. replacement 必须是可直接替换原文敏感词的短词组，不得包含原敏感词，不得为空。
3. 政治敏感表述改为中性、模糊或淡化表述，避免引发审核风险。
4. 粗俗词可用「***」或更委婉说法。
5. 优先参考「参考替换」，但可根据上下文微调使语句通顺。
6. 每个 word 只输出一条 replacement。

只输出 JSON：
{
  "replacements": [
    { "word": "敏感词", "replacement": "替换词", "reason": "简要说明" }
  ]
}

【命中词条】：
{{string.Join("\n", hitLines)}}

【章节正文】：
{{chapterContent}}
""";

        JsonElement json;
        try
        {
            json = await CallOllamaJsonWithStreamAsync(prompt, ct, onStreamChunk);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Sensitive word replacement JSON parse failed");
            return BuildPresetOnlyReplacements(uniqueWords, presetReplacements);
        }

        if (!json.TryGetProperty("replacements", out var replacements) || replacements.ValueKind != JsonValueKind.Array)
            return BuildPresetOnlyReplacements(uniqueWords, presetReplacements);

        var results = new Dictionary<string, SensitiveWordReplacementSuggestion>(StringComparer.Ordinal);
        foreach (var item in replacements.EnumerateArray())
        {
            var word = FirstString(item, "word", "original", "sensitive_word");
            var replacement = FirstString(item, "replacement", "suggestion", "substitute");
            if (string.IsNullOrWhiteSpace(word) || string.IsNullOrWhiteSpace(replacement)) continue;
            if (string.Equals(word, replacement, StringComparison.Ordinal)) continue;
            if (!uniqueWords.Contains(word, StringComparer.Ordinal)
                && !hits.Any(h => string.Equals(h.Word, word, StringComparison.Ordinal)
                                  || string.Equals(h.CanonicalWord, word, StringComparison.Ordinal)))
                continue;

            results[word] = new SensitiveWordReplacementSuggestion(
                replacement.Trim(),
                FirstString(item, "reason", "explanation", "note") ?? "AI 建议");
        }

        foreach (var word in uniqueWords)
        {
            if (results.ContainsKey(word)) continue;
            if (presetReplacements.TryGetValue(word, out var preset))
                results[word] = new SensitiveWordReplacementSuggestion(preset, "词库预设");
        }

        return results;
    }

    public async Task<IReadOnlyList<SensitiveWordHitItem>> DetectSensitiveWordsSupplementAsync(
        string chapterContent,
        IReadOnlyList<SensitiveWordHitItem> existingHits,
        SensitiveWordCatalogInfo catalog,
        CancellationToken ct,
        Func<string, Task>? onStreamChunk = null)
    {
        if (string.IsNullOrWhiteSpace(chapterContent))
            return Array.Empty<SensitiveWordHitItem>();

        var catalogWords = catalog.Categories
            .SelectMany(c => Enumerable.Repeat(c.Name, 1))
            .ToList();
        var known = existingHits
            .Select(h => h.Word)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var prompt = $$"""
你是网络小说合规审核编辑。请检查下面章节正文中是否还有领导人姓名、政治敏感表述、粗俗词等未列出的敏感内容。
要求：
1. word 必须是正文中逐字可找到的原文片段，不可编造。
2. 包含常见变体，如「毛主席」「毛泽東」等。
3. 已检出的词条请忽略：{{(known.Count == 0 ? "无" : string.Join("、", known))}}
4. 词库参考分类：{{string.Join("、", catalog.Categories.Select(c => c.Name))}}
5. 若无额外敏感词，返回空数组。

只输出 JSON：
{
  "hits": [
    {
      "word": "正文中的敏感片段",
      "canonicalWord": "标准词条或同word",
      "categoryId": "leader|political|profanity|other",
      "categoryName": "分类名",
      "severity": "high|medium",
      "context": "包含该词的短句"
    }
  ]
}

【章节正文】：
{{chapterContent}}
""";

        JsonElement json;
        try
        {
            json = await CallOllamaJsonWithStreamAsync(prompt, ct, onStreamChunk);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Sensitive word supplement detection JSON parse failed");
            return Array.Empty<SensitiveWordHitItem>();
        }

        if (!json.TryGetProperty("hits", out var hitsNode) || hitsNode.ValueKind != JsonValueKind.Array)
            return Array.Empty<SensitiveWordHitItem>();

        var occupied = existingHits
            .Select(h => (h.Position, End: h.Position + h.Word.Length))
            .ToList();
        var results = new List<SensitiveWordHitItem>();
        var searchFrom = 0;

        foreach (var item in hitsNode.EnumerateArray())
        {
            var word = FirstString(item, "word", "original", "sensitive_word");
            if (string.IsNullOrWhiteSpace(word)) continue;
            if (!chapterContent.Contains(word, StringComparison.Ordinal)) continue;
            if (known.Contains(word, StringComparer.Ordinal)) continue;

            var index = chapterContent.IndexOf(word, searchFrom, StringComparison.Ordinal);
            if (index < 0) index = chapterContent.IndexOf(word, StringComparison.Ordinal);
            if (index < 0) continue;

            var end = index + word.Length;
            if (occupied.Any(o => index < o.End && end > o.Position))
                continue;

            var canonical = FirstString(item, "canonicalWord", "canonical", "standardWord") ?? word;
            var categoryId = FirstString(item, "categoryId", "category_id") ?? "other";
            var categoryName = FirstString(item, "categoryName", "category_name", "category") ?? "其他敏感";
            var severity = FirstString(item, "severity", "level") ?? "medium";
            var context = FirstString(item, "context", "context_snippet", "snippet")
                ?? ExtractSensitiveSnippet(chapterContent, index, word.Length);

            results.Add(new SensitiveWordHitItem(
                Guid.NewGuid(),
                word,
                canonical,
                categoryId,
                categoryName,
                severity,
                null,
                "AI 补充检出",
                context,
                index));
            occupied.Add((index, end));
            searchFrom = index + word.Length;
        }

        return results;
    }

    private static string ExtractSensitiveSnippet(string text, int index, int length)
    {
        const int radius = 24;
        var start = Math.Max(0, index - radius);
        var end = Math.Min(text.Length, index + length + radius);
        return text[start..end].Replace('\r', ' ').Replace('\n', ' ').Trim();
    }

    private static IReadOnlyDictionary<string, SensitiveWordReplacementSuggestion> BuildPresetOnlyReplacements(
        IReadOnlyList<string> words,
        IReadOnlyDictionary<string, string> presetReplacements)
    {
        var results = new Dictionary<string, SensitiveWordReplacementSuggestion>(StringComparer.Ordinal);
        foreach (var word in words)
        {
            if (presetReplacements.TryGetValue(word, out var preset))
                results[word] = new SensitiveWordReplacementSuggestion(preset, "词库预设");
        }
        return results;
    }

    public async IAsyncEnumerable<string> StreamTextAsync(
        string prompt,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct,
        bool jsonMode = false)
    {
        var resolved = await ResolveWritingAsync(ct);
        await foreach (var chunk in resolved.Client.StreamAsync(prompt, ct, resolved.ModelName, jsonMode))
        {
            yield return chunk;
        }
    }

    public string CleanGeneratedContent(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;

        var cleaned = text;

        var thinkOpen = "<" + "think>";
        var thinkClose = "</" + "think>";
        cleaned = Regex.Replace(cleaned, thinkOpen + "[\\s\\S]*?" + thinkClose, string.Empty, RegexOptions.IgnoreCase | RegexOptions.Singleline);
        cleaned = Regex.Replace(cleaned, "<redacted_thinking>[\\s\\S]*?</redacted_thinking>", string.Empty, RegexOptions.IgnoreCase | RegexOptions.Singleline);
        cleaned = Regex.Replace(cleaned, "```think[\\s\\S]*?```", string.Empty, RegexOptions.IgnoreCase | RegexOptions.Singleline);
        cleaned = Regex.Replace(cleaned, "^\\s*(思考过程|思考|分析|推理|创作说明|写作思路)[:：][\\s\\S]*?(?=\\n\\s*(?:正文|小说正文|润色|第[一二三四五六七八九十百千万0-9]+章|[「\"“])|\\Z)", string.Empty, RegexOptions.IgnoreCase | RegexOptions.Multiline);
        cleaned = Regex.Replace(cleaned, "^\\s*(正文|小说正文)[:：]\\s*", string.Empty, RegexOptions.IgnoreCase | RegexOptions.Multiline);

        var polishMarkers = new[] { "润色后正文", "润色版", "润色后", "修订后正文", "修改后正文", "最终正文", "成稿", "定稿" };
        foreach (var marker in polishMarkers)
        {
            var idx = cleaned.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) continue;

            var after = cleaned[(idx + marker.Length)..].TrimStart(':', '：', ' ', '\r', '\n');
            if (after.Length >= 200)
            {
                cleaned = after;
                break;
            }
        }

        return cleaned.Trim();
    }

    public Task<ResolvedModel> ResolveWritingModelAsync(CancellationToken ct)
        => ResolveWritingAsync(ct);

    // ─── Helpers ──────────────────────────────────────────

    private static bool HasReferenceContext(string? analysisMarkdown)
        => !string.IsNullOrWhiteSpace(analysisMarkdown);

    private static string BuildCreativeFrameworkPrompt(
        string? analysisMarkdown,
        string userDescription,
        string creativeBrief,
        int chapterCount,
        int wordCountPerChapter,
        int audienceGender)
    {
        var hasReference = HasReferenceContext(analysisMarkdown);
        var chapterInstruction = chapterCount > 60
            ? $"全书共 {chapterCount} 章。chapters 数组请输出前 30 章的详细规划，并在 outline_markdown 中说明后续章节的阶段划分与节奏。"
            : $"chapters 必须输出 {chapterCount} 章，每章目标字数 {wordCountPerChapter} 字。";

        var intro = hasReference
            ? "请结合【范本结构化知识（可选参考）】、【用户初始需求】和【本次创作详情概述】"
            : "请结合【用户初始需求】和【本次创作详情概述】";

        var originalityRule = hasReference
            ? "1. 必须原创，不照搬范本人物、势力名、桥段和原句；仅借鉴结构与技法。"
            : "1. 完全原创，自主构建世界观、人物与情节。";

        var referenceSection = hasReference
            ? $"""

【范本结构化知识（可选参考）】：
{Truncate(analysisMarkdown!, 7000)}
"""
            : """

（未提供参考范本，请完全基于用户需求与创作概述进行原创构思。）
""";

        return $$"""
你是网文主编和长篇小说架构师。{{intro}}，生成一部全新原创小说的创作框架。

只输出 JSON 对象，不要 markdown 代码块，不要额外文字。格式：
{
  "new_title": "新书名称（二创时必须更名）",
  "outline_markdown": "# 新书全书大纲\n...",
  "worldbuilding_markdown": "# 世界观设定\n...",
  "character_markdown": "# 角色设定\n...",
  "framework_markdown": "# 创作框架\n...",
  "chapters": [
    { "chapter_number": 1, "title": "章节标题", "description": "本章剧情、冲突、情绪节点、钩子" }
  ]
}

要求：
{{originalityRule}}
2. outline_markdown 包含全书主线、阶段目标、关键转折、结局方向。
3. worldbuilding_markdown 包含背景、规则、势力、禁忌、冲突资源。
4. character_markdown 包含主角、反派、重要配角的性格、背景、关系、成长线。
5. framework_markdown 汇总风格规范、节奏规范、一致性规则、章节生成注意事项；必须包含「场景锚定策略」（地点/氛围/感官铺垫）、「开篇钩子策略」（钩中带景）、「正文紧凑节奏」（每 500~800 字一个节拍、换场先锚定）和「{{NovelEngagementConstraints.SectionHeading}}」（压抑-释放节拍、主角视角代入）。
6. {{chapterInstruction}}
7. 第 1 章 description 须写清开篇强钩子（具体动作/对话/冲突）和 300 字内核心疑问；每章 description 须写清章末具体钩子（未完成动作或危机，禁止空泛预告）。
{{NovelEngagementConstraints.BuildFrameworkChapterDescriptionRule(audienceGender)}}
{{NovelEngagementConstraints.BuildFrameworkAudienceSection(audienceGender)}}
{{referenceSection}}

【用户初始需求】：
{{userDescription}}

【本次创作详情概述】：
{{creativeBrief}}
""";
    }

    private static int ResolveAudienceGenderFromLabel(string audienceLabel)
    {
        if (audienceLabel.Contains('男', StringComparison.Ordinal)) return 1;
        if (audienceLabel.Contains('女', StringComparison.Ordinal)) return 2;
        return 3;
    }

    private Task<ResolvedModel> ResolveWritingAsync(CancellationToken ct)
        => _router.ResolveWithInfoAsync(_userAccessor.UserId, ModelPurpose.Writing, ct);

    private static string BuildSuggestShortStoryTopicsPrompt(
        string material, int count, int audienceGender, string? genreHint)
    {
        var audience = audienceGender switch
        {
            1 => "男频",
            2 => "女频",
            _ => "通用"
        };
        var genreSection = string.IsNullOrWhiteSpace(genreHint)
            ? ""
            : $"\n偏好题材：{genreHint.Trim()}";
        const string jsonExample = "{\"topics\":[{\"title\":\"标题\",\"overview\":\"概要\",\"genre\":\"题材\",\"tags\":\"标签1,标签2\"}]}";
        return $"""
你是短篇网文选题策划。根据用户的创作方向，生成 {count} 个可立即开写的短篇选题。

【用户创作方向】
{material.Trim()}
{genreSection}

【受众】{audience}

要求：
1. 标题要有吸引力、适合平台推荐，并严格贴合用户方向
2. 每篇 overview 150~250 字，写清主角、开篇强钩子（第一句/第一场景）、核心冲突、至少 2 次反转方向与结局走向
3. genre 用 2~4 字题材，如都市、言情、悬疑、科幻
4. tags 为 2~4 个逗号分隔标签

严格输出 JSON，不要 markdown 代码块，不要额外说明：
{jsonExample}
""";
    }

    private static string? NullIfEmpty(string value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task<JsonElement> CallOllamaJsonAsync(string prompt, CancellationToken ct)
        => await CallOllamaJsonWithStreamAsync(prompt, ct, null);

    private async Task<JsonElement> CallOllamaJsonWithStreamAsync(
        string prompt,
        CancellationToken ct,
        Func<string, Task>? onStreamChunk)
    {
        var resolved = await ResolveWritingAsync(ct);
        var sb = new System.Text.StringBuilder();

        await foreach (var chunk in resolved.Client.StreamAsync(prompt, ct, resolved.ModelName, jsonMode: true))
        {
            sb.Append(chunk);
            if (onStreamChunk is not null)
                await onStreamChunk(chunk);
        }

        var text = StripCodeFences(sb.ToString());

        // Try to extract JSON from the response (handles Chinese text prefix/suffix)
        var json = ExtractJson(text);
        if (json is not null)
        {
            try
            {
                return JsonDocument.Parse(json).RootElement.Clone();
            }
            catch (JsonException)
            {
                // fall through
            }
        }

        _logger.LogError(
            "LLM returned non-JSON. Raw response ({Len} chars):\n{Text}",
            text.Length,
            text[..Math.Min(text.Length, 2000)]);
        throw new InvalidOperationException(
            $"LLM 返回了无效的 JSON 格式 (长度 {text.Length})。请检查模型是否正常工作。");
    }

    private async Task<string> CallOllamaTextAsync(string prompt, CancellationToken ct)
    {
        var resolved = await ResolveWritingAsync(ct);
        var text = await resolved.Client.SendAsync(prompt, jsonMode: false, ct, resolved.ModelName);
        return StripCodeFences(text);
    }

    /// <summary>从文本中提取第一个 JSON 对象或数组</summary>
    private static string? ExtractJson(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Trim();

        // 章节目录常输出 JSON 数组；若 `[` 在首个 `{` 之前，必须优先提取数组，否则会只解析到第一章对象。
        var arrayStart = text.IndexOf('[');
        var objectStart = text.IndexOf('{');
        if (arrayStart >= 0 && (objectStart < 0 || arrayStart < objectStart))
        {
            var fromArray = ExtractBalancedJson(text, '[', ']');
            if (fromArray is not null) return fromArray;
        }

        if (objectStart >= 0)
        {
            var fromObject = ExtractBalancedJson(text, '{', '}');
            if (fromObject is not null) return fromObject;
        }

        if (arrayStart >= 0)
        {
            var fromArray = ExtractBalancedJson(text, '[', ']');
            if (fromArray is not null) return fromArray;
        }

        // 部分模型会省略最外层 { }，直接输出 "summary": ... "characters": [...]
        if (text.Contains("\"summary\"", StringComparison.OrdinalIgnoreCase)
            || text.Contains("\"characters\"", StringComparison.OrdinalIgnoreCase)
            || text.Contains("\"book_outline\"", StringComparison.OrdinalIgnoreCase))
        {
            var wrapped = text.Trim();
            if (!wrapped.StartsWith('{')) wrapped = "{" + wrapped;
            wrapped = RepairUnclosedJson(wrapped);
            if (IsValidJson(wrapped)) return wrapped;
        }

        return null;
    }

    private static string? ExtractBalancedJson(string text, char open, char close)
    {
        var start = text.IndexOf(open);
        if (start < 0) return null;

        var depth = 0;
        var inString = false;
        var escaped = false;
        for (var i = start; i < text.Length; i++)
        {
            var ch = text[i];
            if (inString)
            {
                if (escaped) escaped = false;
                else if (ch == '\\') escaped = true;
                else if (ch == '"') inString = false;
                continue;
            }

            if (ch == '"') inString = true;
            else if (ch == open) depth++;
            else if (ch == close) depth--;

            if (depth == 0)
            {
                return text[start..(i + 1)];
            }
        }

        return null;
    }

    private static string RepairUnclosedJson(string text)
    {
        var objectDepth = 0;
        var arrayDepth = 0;
        var inString = false;
        var escaped = false;

        foreach (var ch in text)
        {
            if (inString)
            {
                if (escaped) escaped = false;
                else if (ch == '\\') escaped = true;
                else if (ch == '"') inString = false;
                continue;
            }

            if (ch == '"') inString = true;
            else if (ch == '{') objectDepth++;
            else if (ch == '}') objectDepth--;
            else if (ch == '[') arrayDepth++;
            else if (ch == ']') arrayDepth--;
        }

        var repaired = text.TrimEnd();
        while (arrayDepth-- > 0) repaired += "]";
        while (objectDepth-- > 0) repaired += "}";
        return repaired;
    }

    private static bool IsValidJson(string text)
    {
        try
        {
            using var _ = JsonDocument.Parse(text);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string StripCodeFences(string text)
    {
        text = text.Trim();
        if (text.StartsWith("```json")) text = text["```json".Length..];
        else if (text.StartsWith("```")) text = text["```".Length..];
        if (text.EndsWith("```")) text = text[..^"```".Length];
        return text.Trim();
    }

    private static string GetString(JsonElement el, string key) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(key, out var v)
            ? v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : v.ToString()
            : string.Empty;

    private static string FirstString(JsonElement el, params string[] keys)
    {
        if (el.ValueKind != JsonValueKind.Object) return string.Empty;
        foreach (var key in keys)
        {
            if (el.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null)
            {
                return v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : v.ToString();
            }
        }
        // LLM 常返回 PascalCase 或与 prompt 不一致的字段名
        foreach (var prop in el.EnumerateObject())
        {
            foreach (var key in keys)
            {
                if (string.Equals(prop.Name, key, StringComparison.OrdinalIgnoreCase)
                    && prop.Value.ValueKind != JsonValueKind.Null)
                {
                    return prop.Value.ValueKind == JsonValueKind.String
                        ? prop.Value.GetString() ?? string.Empty
                        : prop.Value.ToString();
                }
            }
        }
        return string.Empty;
    }

    private static string? FirstNullableString(JsonElement el, params string[] keys)
    {
        var value = FirstString(el, keys);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static int? TryGetInt(JsonElement el, params string[] keys)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        foreach (var key in keys)
        {
            if (!el.TryGetProperty(key, out var v)) continue;
            if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n)) return n;
            if (v.ValueKind == JsonValueKind.String && int.TryParse(v.GetString(), out n)) return n;
        }
        foreach (var prop in el.EnumerateObject())
        {
            foreach (var key in keys)
            {
                if (!string.Equals(prop.Name, key, StringComparison.OrdinalIgnoreCase)) continue;
                if (prop.Value.ValueKind == JsonValueKind.Number && prop.Value.TryGetInt32(out var n)) return n;
                if (prop.Value.ValueKind == JsonValueKind.String && int.TryParse(prop.Value.GetString(), out n)) return n;
            }
        }
        return null;
    }

    /// <summary>当 JSON 未提供 role 时，从简介/性格/剧情状态中推断角色定位。</summary>
    internal static string? InferCharacterRole(string? description, string? personality, string? plotState)
    {
        foreach (var source in new[] { description, personality, plotState })
        {
            if (string.IsNullOrWhiteSpace(source)) continue;
            foreach (var (keyword, label) in RoleKeywordHints)
            {
                if (source.Contains(keyword, StringComparison.Ordinal)) return label;
            }
        }
        return null;
    }

    private static readonly (string Keyword, string Label)[] RoleKeywordHints =
    [
        ("女主角", "女主角"),
        ("男主角", "男主角"),
        ("女主", "女主"),
        ("男主", "男主"),
        ("主角", "主角"),
        ("反派", "反派"),
        ("配角", "配角"),
        ("龙套", "龙套"),
    ];

    private static double? TryGetDouble(JsonElement el, params string[] keys)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        foreach (var key in keys)
        {
            if (!el.TryGetProperty(key, out var v)) continue;
            if (v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var n)) return n;
            if (v.ValueKind == JsonValueKind.String && double.TryParse(v.GetString(), out n)) return n;
        }
        foreach (var prop in el.EnumerateObject())
        {
            foreach (var key in keys)
            {
                if (!string.Equals(prop.Name, key, StringComparison.OrdinalIgnoreCase)) continue;
                if (prop.Value.ValueKind == JsonValueKind.Number && prop.Value.TryGetDouble(out var n)) return n;
                if (prop.Value.ValueKind == JsonValueKind.String && double.TryParse(prop.Value.GetString(), out n)) return n;
            }
        }
        return null;
    }

    private static string? GetNullableString(JsonElement el, string key) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(key, out var v) ? v.GetString() : null;

    private static string Truncate(string text, int maxLen) =>
        text.Length <= maxLen ? text : text[..maxLen] + "\n\n[……已截断……]";

    private static List<ChapterOllamaResult> NormalizeVolumeChapters(List<ChapterOllamaResult> chapters, VolumeOllamaResult volume)
    {
        var normalized = chapters
            .Where(c => !string.IsNullOrWhiteSpace(c.Title) || !string.IsNullOrWhiteSpace(c.Description))
            .Select((c, i) => new ChapterOllamaResult(
                c.ChapterNumber >= volume.ChapterStart && c.ChapterNumber <= volume.ChapterEnd
                    ? c.ChapterNumber
                    : volume.ChapterStart + i,
                string.IsNullOrWhiteSpace(c.Title) ? $"第{volume.ChapterStart + i}章" : c.Title,
                c.Description))
            .Where(c => c.ChapterNumber <= volume.ChapterEnd)
            .GroupBy(c => c.ChapterNumber)
            .Select(g => g.First())
            .OrderBy(c => c.ChapterNumber)
            .ToList();
        return normalized
            .Select(NovelChapterNormalizer.Normalize)
            .ToList();
    }

    private static ChapterOllamaResult ParseChapterLine(string line, int fallbackNumber)
    {
        var text = line.Trim();
        if (string.IsNullOrWhiteSpace(text)) return new ChapterOllamaResult(fallbackNumber, $"第{fallbackNumber}章", string.Empty);

        var match = Regex.Match(text, @"第?\s*(\d+)\s*章?[：:\.、\-\s]*(.*)");
        var number = fallbackNumber;
        if (match.Success && int.TryParse(match.Groups[1].Value, out var parsed))
        {
            number = parsed;
            text = match.Groups[2].Value.Trim();
        }

        var title = text;
        var description = string.Empty;
        foreach (var separator in new[] { "——", "--", "：", ":", " - ", "；", ";" })
        {
            var index = text.IndexOf(separator, StringComparison.Ordinal);
            if (index <= 0) continue;
            title = text[..index].Trim();
            description = text[(index + separator.Length)..].Trim();
            break;
        }

        if (string.IsNullOrWhiteSpace(title)) title = $"第{number}章";
        return new ChapterOllamaResult(number, title, description);
    }

    private static List<JsonElement> ToArrayItems(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            return element.EnumerateArray().ToList();
        }

        if (element.ValueKind == JsonValueKind.Object)
        {
            if (LooksLikeChapterObject(element))
            {
                return [element];
            }

            var values = element.EnumerateObject()
                .Select(p => p.Value)
                .Where(v => v.ValueKind is JsonValueKind.Object or JsonValueKind.String)
                .ToList();
            if (values.Count > 0) return values;
        }

        if (element.ValueKind == JsonValueKind.String)
        {
            return new List<JsonElement> { element };
        }

        return new List<JsonElement>();
    }

    private static bool LooksLikeChapterObject(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object) return false;

        ReadOnlySpan<string> titleKeys = ["title", "chapter_title", "chapterTitle", "章节标题", "name", "名称"];
        foreach (var key in titleKeys)
        {
            if (element.TryGetProperty(key, out _)) return true;
        }

        ReadOnlySpan<string> numberKeys = ["chapter_number", "chapterNumber", "number", "no", "序号", "章节序号"];
        foreach (var key in numberKeys)
        {
            if (element.TryGetProperty(key, out _)) return true;
        }

        foreach (var prop in element.EnumerateObject())
        {
            foreach (var key in titleKeys)
            {
                if (string.Equals(prop.Name, key, StringComparison.OrdinalIgnoreCase)) return true;
            }
            foreach (var key in numberKeys)
            {
                if (string.Equals(prop.Name, key, StringComparison.OrdinalIgnoreCase)) return true;
            }
        }

        return false;
    }

    /// <summary>从 JsonElement 中提取第一个数组（直接是数组则返回自身，是对象则找第一个数组属性）</summary>
    private static JsonElement FindArray(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
            return element;

        if (element.ValueKind == JsonValueKind.Object)
        {
            // Try common array key names first
            foreach (var key in new[] { "characters", "character_list", "main_characters", "roles", "relations", "chapters", "chapter_list", "volume_chapters", "volumeChapters", "items", "data", "result", "results", "list", "角色", "角色列表", "主要角色", "人物", "人物列表", "关系", "章节", "章节列表", "本卷章节", "目录" })
            {
                if (element.TryGetProperty(key, out var prop) && prop.ValueKind == JsonValueKind.Array)
                    return prop;
            }

            // Fallback: return the first array property found
            foreach (var prop in element.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.Array)
                    return prop.Value;
            }
        }

        return element;
    }
}

public sealed record TypoOllamaResult(string Original, string Suggestion, string? Reason, string? ContextSnippet);

public sealed record SensitiveWordReplacementSuggestion(string Replacement, string? Reason);
