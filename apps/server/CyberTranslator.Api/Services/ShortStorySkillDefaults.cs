namespace CyberTranslator.Api.Services;

public static class ShortStorySkillDefaults
{
    public const string DefaultName = "短篇创作核心要点";
    public const string HookSectionHeading = "## 开篇钩子 · 强吸引力";
    public const string TwistSectionHeading = "## 反转设计 · 强冲击";

    public const string DefaultContent = """
# 短篇小说创作核心要点

## 开篇钩子 · 强吸引力

### 第一句定生死（短篇尤甚）
- **禁止慢热**：不要天气、环境铺陈、人物起床、回忆闪回、世界观介绍开头。
- **第一句必须是事件**：动作、对话、冲突、异常、羞辱、危机——读者立刻知道「出事了」。
- **150 字内**落地强钩子，让读者产生「接下来会怎样」的具体疑问（不是模糊好奇）。

### 强钩子类型（择一二，开篇即用）
- **冲突钩子**：人物正在遭遇对抗、羞辱、倒计时、不可逆选择
- **悬念钩子**：反常细节、不对劲的物件、说不通的一句话
- **情绪钩子**：极端处境（被抛弃、被冤枉、绝境翻盘前夜）
- **反差钩子**：预期与现实的剧烈落差，一句话或一个动作呈现

### 背景延后
- 人物关系、前情、设定通过**对话和行动中**自然露出，开篇禁止信息倾倒。

## 正文节奏 · 紧凑推进

- 全文按**六步压缩结构**推进，每步之间不留空档：
  **强钩子开篇 → 快速铺背景（≤20%篇幅）→ 冲突升级 → 中段小反转 → 高潮大反转 → 收束结局**
- 每 **200~400 字**至少推进一个戏剧节拍；每段只写一个节拍，写完自问「删了这段剧情还走得通吗？」
- 禁止连续 2 段以上纯叙述/心理分析而无事件；对话超过 2 轮寒暄必须转入冲突或信息。
- 描写服务情节：一个细节要么制造悬念，要么强化情绪，要么为反转埋伏笔，否则删掉。
- 高潮段用短句、快节奏；过渡段不超过 150 字无事件。

## 反转设计 · 强冲击

- 短篇至少 **2 次有效反转**（中段 1 次 + 高潮 1 次），最好 3 次。
- **反转必须来自具体事件**（证据出现、对话露馅、行为背叛、身份揭露），禁止「其实他是……」式旁白总结。
- 反转前要有**可见伏笔**（前文 1~2 处细节或对话），但读者第一遍读不应轻易猜到。
- 反转节奏：铺垫要短（1~3 段），揭露要快（1 个动作/对话/物件），后果立刻落地。
- 禁止弱反转：「原来他只是误会了」（无新信息）、「一切是梦」、无代价的巧合救场。

### 反转类型参考
- 身份反转：你以为的弱者/恶人/盟友，其实是……
- 动机反转：他做这件事不是因为 A，而是因为 B（用行为证明）
- 因果反转：导致结局的关键一步，在前文已被不经意写过

## 人物与对话

- 人物要鲜明，置于**极致困境**中做选择；选择即性格。
- 对话推动冲突与信息，禁止角色礼貌寒暄解释世界观。
- 主题通过故事自然流露，禁止段末说教总结。

## 结局

- 结尾收束主题，给出明确结局或强余韵，避免开放式烂尾。
- 最后一段最好是**具体动作或画面**，不用感叹句总结全篇。

## 去 AI 味 · 行文硬约束

- 禁用：「不是……而是……」「与其说……不如说……」等对照句式
- 少用段首套话：「这一刻」「与此同时」「然而」
- 心理用具体念头、身体感受呈现，避免「心中涌起」「不禁」「深吸一口气」
- 对话像真人说话，叙述者不做作者旁白式总结

## 爽点 · 代入感

### 压抑-释放（短篇至少 3 轮）
- 压抑写具体困境与细节，让读者代入；释放用具体事件，禁止旁白总结爽感。
- 短篇节奏紧：每 200~400 字至少一轮压抑或释放节拍。

### 代入感
- 贴近主角视角与身体感受；情绪用喉紧、手抖、耳根热等细节，少用抽象判断。
""";

    /// <summary>生成正文时若 SKILL 未含新版约束，自动追加的附录。</summary>
    public static string HardConstraintsAppendix => """

## 开篇钩子 · 强吸引力（生成硬约束）

- 第一句必须是动作/对话/冲突/异常，禁止慢热开场。
- 150 字内落地强钩子，抛出核心冲突与具体疑问。
- 背景信息全部延后，通过对话和行动中自然露出。

## 正文节奏 · 紧凑推进（生成硬约束）

- 每 200~400 字至少一个戏剧节拍；每段只写一个节拍。
- 禁止连续 2 段以上纯叙述/心理分析而无事件推进。
- 六步压缩：强钩子 → 快铺背景 → 冲突升级 → 中段反转 → 高潮大反转 → 收束结局。

## 反转设计 · 强冲击（生成硬约束）

- 全文至少 2 次有效反转，用具体事件揭露，禁止旁白式总结。
- 反转前须有可见伏笔，揭露后立刻产生后果。
- 禁止弱反转（误会、梦境、无代价巧合救场）。

## 去 AI 味 · 行文硬约束

- 禁用「不是……而是……」类对照句；转折靠情节，不靠关联词。
- 心理与情绪用细节呈现，对话推动情节，禁止段末说教。
""";

    /// <summary>注入短篇正文生成 prompt 的硬约束块。</summary>
    public static string GenerationPromptBlock => """
        【短篇开篇钩子（最高优先级）】
        1. 第一句必须是动作、对话、冲突或异常——禁止天气、回忆、世界观、人物照镜子式慢热。
        2. 前 150 字内落地强钩子，让读者产生「接下来会怎样」的具体疑问。
        3. 背景与世界观通过对话和行动中自然露出，开篇禁止信息倾倒。

        【短篇节奏 · 紧凑推进】
        4. 每 200~400 字至少推进一个戏剧节拍；每段只写一个节拍，冗余描写直接删掉。
        5. 结构压缩：强钩子开篇 → 快铺背景（≤20%篇幅）→ 冲突升级 → 中段反转 → 高潮大反转 → 收束结局。
        6. 禁止连续 2 段以上纯叙述/心理而无事件；对话超过 2 轮寒暄必须转入冲突。

        【短篇反转 · 强冲击】
        7. 全文至少 2 次有效反转（中段 + 高潮），用具体事件/证据/行为揭露，禁止「原来他是……」式旁白点题。
        8. 反转前须有 1~2 处可见伏笔；揭露后立刻产生后果，禁止弱反转（误会、梦境、巧合救场）。

        【去 AI 味】
        9. 禁用「不是……而是……」等对照句；少用「这一刻」「然而」；心理用细节呈现，禁止段末说教总结。

        【爽点 · 代入感】
        10. 全文至少 3 轮「压抑→释放」；压抑写具体细节，释放用具体事件，禁止旁白宣布爽感。
        11. 全程主角视角与身体感受，禁止全知旁白；对话每句施压、反击或暴露信息。
        """;

    public static string CombineSkillContents(IReadOnlyList<string> contents)
    {
        if (contents.Count == 0) return DefaultContent;
        return string.Join("\n\n---\n\n", contents.Select((s, i) => $"## SKILL {i + 1}\n\n{s.Trim()}"));
    }

    public static bool ContainsHookConstraints(string? skillMarkdown)
        => !string.IsNullOrWhiteSpace(skillMarkdown)
           && skillMarkdown.Contains(HookSectionHeading, StringComparison.Ordinal);

    public static string EnsureConstraints(string? skillMarkdown)
    {
        if (string.IsNullOrWhiteSpace(skillMarkdown))
            return DefaultContent;

        if (ContainsHookConstraints(skillMarkdown))
            return skillMarkdown;

        return skillMarkdown.TrimEnd() + "\n" + HardConstraintsAppendix;
    }

    /// <summary>
    /// 由用户设定的目标字数推导写作预算：下限 / 目标 / 硬上限。
    /// 用户填的是「目标字数」，不是「随便写短一点只要别超」。
    /// </summary>
    public static (int MinWords, int TargetWords, int HardMax) ResolveWordBudget(int maxWordCount)
    {
        var target = Math.Clamp(maxWordCount, 1000, 50000);
        var minWords = Math.Max(800, (int)(target * 0.75));
        var hardMax = target;
        return (minWords, target, hardMax);
    }

    /// <summary>
    /// 按目标汉字数估算远程 API 的 max_tokens。
    /// 不传时多数中转默认约 4k completion，中文只能出两三千字，扩写也会被截断。
    /// </summary>
    public static int EstimateCompletionTokens(int targetWords)
    {
        var target = Math.Clamp(targetWords, 1000, 50000);
        // 中文约 1 字 ≈ 1.5~2 token，再留写作余量
        var estimated = (int)(target * 2.2) + 2048;
        return Math.Clamp(estimated, 8192, 32768);
    }

    /// <summary>写入模型交互面板顶部的请求参数摘要（便于核对是否传到远程）。</summary>
    public static string BuildRequestParamsBanner(
        int maxWordCount,
        string modelLabel,
        int maxTokens,
        string phase,
        int? currentWordCount = null)
    {
        var (minWords, targetWords, hardMax) = ResolveWordBudget(maxWordCount);
        var currentLine = currentWordCount is int c
            ? $"当前已生成字数: {c}\n"
            : string.Empty;
        return $"""
========== 短篇 · {phase} · 请求参数 ==========
用户目标字数(MaxWordCount): {maxWordCount}
写作预算: 下限 {minWords} / 目标 {targetWords} / 硬上限 {hardMax}
{currentLine}远程 max_tokens: {maxTokens}（未设置时网关常默认 ~4096，会导致只写几千字）
字数是否写入 Prompt: 是（见下方「目标字数约 {targetWords} 字」等要求）
模型: {modelLabel}
==============================================

""";
    }

    /// <summary>短篇小说润色 prompt（单篇一体，禁止续写第二章）。</summary>
    public static string BuildPolishPrompt(
        string content,
        string skillMarkdown,
        int maxWordCount,
        int referenceWordCount,
        string? polishInstruction)
    {
        var (minBudget, targetWords, hardMax) = ResolveWordBudget(maxWordCount);
        var minWords = Math.Max(minBudget, (int)(referenceWordCount * 0.9));
        if (referenceWordCount < minBudget)
            minWords = minBudget;
        var skillPreview = skillMarkdown.Length > 3500 ? skillMarkdown[..3500] : skillMarkdown;
        var contentPreview = content.Length > 12000 ? content[..12000] : content;

        return $"""
你是资深短篇小说润色编辑。请在不改变核心剧情与结局的前提下，润色下面这篇**完整短篇小说**。

要求：
1. 输出仍是一篇完整短篇小说，禁止续写、禁止只输出片段或提纲，禁止出现「第二章」「下一章」等分章标记。
2. 保留主线、至少 2 次反转与明确结局；强化开篇钩子、节奏紧凑度与反转冲击。
3. 润色后目标约 {targetWords} 字；不少于 {minWords} 字，**不超过 {hardMax} 字**。若原文偏短，请展开场景与对话补足到目标区间，禁止越润越短。
4. 只输出润色后正文，不要标题、不要解释、不要 Markdown 包裹。

{GenerationPromptBlock}

【额外润色要求】
{polishInstruction ?? "无"}

【短篇写作 SKILL】
{skillPreview}

【原正文】
{contentPreview}
""";
    }

    /// <summary>短篇偏短时：在保留结局的前提下扩写至目标字数。</summary>
    /// <returns>prompt 文本，以及是否为「续写拼接」模式（true=只输出新增段落，需拼到原稿后）。</returns>
    public static (string Prompt, bool AppendContinuation) BuildExpandPrompt(
        string draft,
        string title,
        string overview,
        string skillMarkdown,
        int maxWordCount,
        int currentWordCount)
    {
        var (minWords, targetWords, hardMax) = ResolveWordBudget(maxWordCount);
        var skillPreview = skillMarkdown.Length > 3000 ? skillMarkdown[..3000] : skillMarkdown;
        var need = Math.Max(0, minWords - currentWordCount);
        // 已有一定篇幅时用续写：避免整篇重写再次撞上 completion 上限
        var useContinue = currentWordCount >= Math.Max(1500, minWords / 3);

        if (useContinue)
        {
            var tail = draft.Length > 6000 ? draft[^6000..] : draft;
            var prompt = $"""
你是短篇小说续写编辑。当前草稿约 {currentWordCount} 字，尚未达到目标。请**只输出续写新增部分**（不要重复已有正文，不要重写开头）。

要求：
1. 紧接下文末尾继续写，保持人称、文风、人物与伏笔一致。
2. 通过新的场景、对话交锋、动作与情绪递进补足篇幅；每段推进情节，禁止注水。
3. 本次续写至少补足约 {need} 字；全文目标约 {targetWords} 字（下限 {minWords}，上限 {hardMax}）。若尚未写到结局，请在本段内推向高潮与收束。
4. 只输出续写正文，不要标题、不要「接上文」等说明、不要 Markdown。

【标题】{title}
【概要】{overview}

【短篇写作 SKILL】
{skillPreview}

【已有正文末尾（供衔接，请勿重复）】
{tail}
""";
            return (prompt, true);
        }

        var draftPreview = draft.Length > 14000 ? draft[..14000] : draft;
        var fullPrompt = $"""
你是短篇小说扩写编辑。下面这篇草稿只有约 {currentWordCount} 字，远低于目标。请输出**完整扩写后的全文**（不是片段续写）。

要求：
1. 保留标题主旨、核心冲突、关键反转与最终结局，不要另起炉灶。
2. 通过增加场景落地、对话交锋、动作链、感官细节与情绪递进来扩写；仍须每段推进情节，禁止注水与重复段。
3. 扩写后目标约 {targetWords} 字，至少 {minWords} 字（大约还需补足 {need} 字以上），不得超过 {hardMax} 字。
4. 只输出完整小说正文，不要标题、不要解释、不要 Markdown。

【标题】{title}
【概要】{overview}

【短篇写作 SKILL】
{skillPreview}

【当前草稿】
{draftPreview}
""";
        return (fullPrompt, false);
    }

    /// <summary>短篇内部质量审校（单篇，非多章连续性）。</summary>
    public static string BuildQualityReviewPrompt(
        string outlineMarkdown,
        string content,
        int maxWordCount)
    {
        var (_, targetWords, hardMax) = ResolveWordBudget(maxWordCount);
        var outlinePreview = outlineMarkdown.Length > 2000 ? outlineMarkdown[..2000] : outlineMarkdown;
        var contentPreview = content.Length > 8000 ? content[..8000] : content;

        return $"""
你是短篇小说质量审校。请检查下面这篇**完整短篇小说**是否符合 SKILL 与大纲要求（注意：这是单篇作品，不是分章长篇）。

输出 Markdown 报告，必须包含：
- 结论：通过/需修正
- 开篇钩子（150 字内是否有强钩子）
- 节奏与反转（是否至少 2 次有效反转、是否紧凑）
- 结局收束
- 字数是否接近目标（约 {targetWords} 字，上限 {hardMax}）
- 需要修正的问题清单
- 可直接用于润色的建议

【大纲/概要】
{outlinePreview}

【正文】
{contentPreview}

目标字数：约 {targetWords} 字（上限 {hardMax}）
""";
    }
}
