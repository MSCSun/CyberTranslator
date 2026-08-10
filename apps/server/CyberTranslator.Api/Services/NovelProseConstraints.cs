namespace CyberTranslator.Api.Services;

/// <summary>全书/章节正文生成时共用的行文约束（场景锚定、开篇钩子、紧凑节奏、去 AI 味）。</summary>
internal static class NovelProseConstraints
{
    public const string SectionHeading = "## 去 AI 味 · 行文硬约束";
    public const string SceneAnchoringSectionHeading = "## 场景锚定 · 沉浸式铺垫";
    public const string HookSectionHeading = "## 开篇钩子 · 强吸引力";
    public const string PacingSectionHeading = "## 正文节奏 · 紧凑推进";

    public static string SceneAnchoringAppendix => $"""
        {SceneAnchoringSectionHeading}

        ### 基本原则
        - 长篇小说需要**可感的空间与氛围**，让读者知道人物「在哪、何时、周遭怎样」；禁止干巴巴直接抛对话或事件。
        - 环境描写必须**嵌在动作与感知里**，服务情绪、悬念或冲突；禁止与情节无关的纯景物段、独立风景铺陈、空洞全景慢热。
        - 描写优先**具体可触**：光线、声音、气味、温度、材质、空间布局——至少选其二，且与当下戏剧节拍相关。

        ### 开篇与章首（前 150~250 字）
        - 第 1 章：第一句仍要有**事件/冲突/异常**勾子，但同一段或紧接下一段须让读者立刻定位场景（地点类型、时间感、1~2 个氛围细节）。
        - 续章：从上一章末 3 秒内的感官延续切入，并**补一句空间锚点**（仍在何处、周围有何变化），禁止无场景信息的硬切。
        - 禁止：纯天气段、起床照镜子、回忆童年、世界观说明书式开头。

        ### 场景切换
        - 进入新地点时，用 **2~4 句**锚定（谁到达/看见什么、空间格局、环境声光气味），再接人物动作或对话。
        - 切换须有可见过渡：移动、开门、转角、交通工具、视角转移——不用「时间一晃」「与此同时在另一处」。

        ### 章内密度
        - 每个主要场景段落开头，至少 **1 个**环境细节强化情绪或悬念。
        - 冲突/对话进行时，穿插身体感受与环境反馈（脚步、回声、风、物件），避免「悬浮对白」。
        - 高潮可短句快节奏，但**不可完全无场景**；战/逃/对峙仍需空间与感官支撑。
        """;

    /// <summary>写入 writing_skill.md 的固定章节（若尚未存在则追加）。</summary>
    public static string HookAndPacingAppendix => $"""
        {HookSectionHeading}

        ### 开篇原则（前 200~300 字决定读者去留）
        - **钩中带景**：开篇须有强事件（动作、对话、冲突、异常），同时 150 字内让读者知道场景与氛围——通过感官细节呈现，不单写景物。
        - **禁止空泛慢热**：不要纯天气/风景段、人物起床照镜子、回忆童年、世界观说明书式开头。
        - **强钩子类型**（择其一二，开篇 300 字内落地）：
          - 冲突钩子：人物正在遭遇阻碍/对抗/羞辱/危机
          - 悬念钩子：反常现象、未解之谜、令人不安的细节
          - 情绪钩子：极端处境（绝境、背叛、倒计时、不可逆选择）
          - 反差钩子：预期与现实的剧烈落差（一句话或一个动作呈现）
        - 背景信息**延后**：世界观、人物关系、前情通过对话和行动中自然露出，不在开篇集中交代。
        - 第 1 章开篇额外要求：300 字内让读者产生「想知道后面怎样」的具体疑问，且能感知故事发生的具体场所。

        ### 章内衔接
        - 非第 1 章：开头**禁止复述**上一章情节；从上一章末 3 秒内的具体感官/动作切入，并点明空间位置。
        - 场景切换先锚定地点与氛围（2~4 句），再接事件；不用「时间一晃」「与此同时在另一处」式跳转。

        {PacingSectionHeading}

        ### 节拍密度
        - 每 500~800 字至少推进**一个**可见戏剧节拍（冲突升级、信息揭露、关系变化、选择后果）。
        - 每段只写一个节拍：动作 → 反应 → 后果；写完自问「这段删了，剧情还走得通吗？」若走得通则该段冗余。
        - 禁止「信息倾倒段」：连续 3 段以上纯叙述背景/设定/心理分析而无事件推进。

        ### 场景与对话
        - 对话必须**推动冲突或改变局势**，禁止两人礼貌寒暄超过 2 轮；对话时穿插环境声、肢体与空间细节，避免悬浮对白。
        - 描写服务情节：一个细节要么制造悬念，要么强化情绪，要么揭示人物或锚定地点；否则删掉。
        - 高潮段短句、快节奏；过渡段可稍缓，但换场须先给 2~4 句场景锚定。

        ### 章末
        - 钩子来自**未完成的动作或新出现的具体危机**，不用感叹句总结全章。
        - 禁止「他/她不知道，更大的危险正在逼近」式空泛预告；给出读者能看见/听见的具体异象。
        """;

    public static string DeAiFlavorAppendix => $"""
        {SectionHeading}

        ### 禁用句式（全章累计出现不得超过 1 次，最好为 0）
        - 「不是……而是……」「不是……是因为……」「并非……而是……」
        - 「与其说……不如说……」「不是 A，是 B」「不是因为……而是因为……」
        - 段首连用：「这一刻，」「与此同时，」「就在这时，」「然而，」
        - 空泛心理：「心中涌起」「不禁」「不由得」「深吸一口气，试图……」
        - 廉价比喻：「仿佛……一般」「宛如……般」连续堆砌
        - 说教总结：「显然」「毫无疑问」「不言而喻」「说到底」「总而言之」

        ### 叙事推进（必须遵守）
        - 按**时间线 + 因果链**写：动作 → 观察/对话 → 反应 → 后果，一段只推进一个戏剧节拍。
        - 转折必须来自**事件、选择、对话或环境变化**，禁止用关联词硬转。
        - 禁止「这里说两句、那里说两句」的拼盘式段落；场景切换要有可见动作或时空锚点。
        - 心理活动写**具体念头、记忆碎片、身体感受**，不写抽象判断句。
        - 对话承担冲突与信息，禁止所有角色都在解释剧情；叙述者少做「作者旁白式总结」。

        ### 节奏与衔接
        - 上一段未尽的动作/情绪/悬念，下一段要有承接（人还在做什么、话有没有接下去）。
        - 重要信息通过场景细节露出，少用「他意识到/他终于明白」式点题。
        """;

    public static string BookSkillAppendix =>
        SceneAnchoringAppendix + "\n\n"
        + HookAndPacingAppendix + "\n\n"
        + NovelEngagementConstraints.CoreEngagementAppendix + "\n\n"
        + NovelEngagementConstraints.GeneralAudienceAppendix + "\n\n"
        + DeAiFlavorAppendix;

    /// <summary>每次生成章节正文时注入 prompt 的硬约束块。</summary>
    public static string ChapterGenerationPromptBlock => """
        【场景锚定 · 沉浸式铺垫（长篇必读）】
        1. 读者必须能感知「在哪、何时、周遭怎样」：光线/声音/气味/温度/空间布局，描写嵌在动作里，禁止纯景物段。
        2. 新场景切入先 2~4 句锚定地点与氛围，再接冲突或对话；禁止无场景信息的硬切、悬浮对白。
        3. 每个主要场景段落开头至少 1 个环境细节；冲突进行时穿插身体感受与环境反馈。

        【开篇钩子 · 强吸引力】
        4. 开篇第一句须有动作、对话、冲突或异常；禁止纯天气、起床照镜子、回忆闪回、世界观介绍式慢热。
        5. 前 200~300 字内：强钩子落地 + 场景定位（读者知道具体场所与氛围）；背景延后，禁止信息倾倒。
        6. 非第 1 章开头禁止复述上章；从上一章末尾 3 秒内的感官延续切入，并点明空间位置。

        【正文节奏 · 紧凑推进】
        7. 每 500~800 字至少推进一个可见戏剧节拍；每段只写一个节拍，冗余描写删掉，但**场景锚定不可省**。
        8. 禁止连续 3 段以上纯叙述/心理分析而无事件推进；对话超过 2 轮寒暄须转入冲突或信息。
        9. 章末钩子须是未完成的动作或具体危机，禁止空泛预告和感叹句总结。

        【去 AI 味 · 行文硬约束】
        10. 全章禁用或极少使用：「不是……而是/是因为……」「并非……而是……」「与其说……不如说……」——用具体动作、对话或结果呈现。
        11. 少用段首套话：「这一刻」「与此同时」「就在这时」「然而」；转折靠情节，不靠关联词。
        12. 叙事线性流畅：同一场景内按因果推进，换场景时给出可见过渡（谁动身、到哪里、看见什么）。
        13. 心理与情绪用细节呈现（手、呼吸、沉默、物件、环境声），避免「心中涌起」「不禁」「深吸一口气」等模板句。
        14. 每写完一段，自问：这段在时间上接上一段哪里？场景是否可感？若答不上来，重写衔接。
        """;

    /// <summary>按受众追加爽点/代入感硬约束（生成时与 audienceGender 联用）。</summary>
    public static string BuildChapterGenerationBlock(int audienceGender)
        => ChapterGenerationPromptBlock + "\n\n" + NovelEngagementConstraints.BuildChapterGenerationBlock(audienceGender);

    /// <summary>章节 SKILL 生成时的输出要求补充。</summary>
    public static string ChapterSkillGenerationHint => """
        8. **场景锚定**：写明本章主要场景（地点、时间、氛围关键词），每个场景切换的 2~4 句铺垫要点，以及须出现的感官细节（光/声/气味/材质等）。
        9. **去 AI 味约束**：列出本章需避免的句式（尤其「不是…而是…」类对照句）和 2~3 条衔接要点。
        """ + NovelEngagementConstraints.BuildChapterSkillEngagementHint(3);

    /// <summary>润色时的额外约束。</summary>
    public static string PolishPromptBlock => """
        6. 补足场景锚定：生硬直切、悬浮对白、缺地点感的段落，加入 2~4 句嵌在动作里的环境/感官细节；禁止改成纯景物慢热。
        7. 删改「不是……而是……」「不是……是因为……」等对照句式，改为具体叙述。
        8. 合并跳跃段落，补足动作链与空间过渡；去掉段首「这一刻/然而/与此同时」等套话。
        9. 删减无情节功能的寒暄对话，确保每 500~800 字有一个节拍推进；保留服务情绪/悬念的场景细节。
        10. 让转折来自事件本身，读起来像连续发生的现场，而非提纲扩写。
        11. 章末改为具体动作/危机钩子，去掉感叹句总结和空泛预告。
        """ + NovelEngagementConstraints.BuildPolishEngagementBlock(3);

    /// <summary>根据章节序号返回开篇额外提示。</summary>
    public static string BuildOpeningHint(int chapterNumber)
        => chapterNumber <= 1
            ? """
              【本章为第 1 章 · 开篇特别要求】
              - 第一句须有事件（动作/对话/冲突/异常），禁止纯景物/回忆/说明书式慢热。
              - 150 字内让读者感知具体场所与氛围（嵌在动作里的感官细节）。
              - 300 字内抛出核心冲突，让读者产生「这个人/这件事会怎样」的具体疑问。
              """
            : """
              【本章为续章 · 衔接特别要求】
              - 开头禁止复述上一章；从上一章末尾 3 秒内的感官延续切入，并点明仍在何处/周遭有何变化。
              - 前 150 字内回收上一章末的悬念或动作余势，同时给出空间锚点。
              """;

    public static bool SkillContainsConstraints(string? skillMarkdown)
        => !string.IsNullOrWhiteSpace(skillMarkdown)
           && skillMarkdown.Contains(SectionHeading, StringComparison.Ordinal);

    public static bool SkillContainsHookConstraints(string? skillMarkdown)
        => !string.IsNullOrWhiteSpace(skillMarkdown)
           && skillMarkdown.Contains(HookSectionHeading, StringComparison.Ordinal);

    public static bool SkillContainsSceneAnchoringConstraints(string? skillMarkdown)
        => !string.IsNullOrWhiteSpace(skillMarkdown)
           && skillMarkdown.Contains(SceneAnchoringSectionHeading, StringComparison.Ordinal);

    /// <summary>返回 skill 中缺失的固定附录片段，供增量追加。</summary>
    public static string? GetMissingSkillAppendix(string? skillMarkdown)
    {
        if (string.IsNullOrWhiteSpace(skillMarkdown))
        {
            return BookSkillAppendix;
        }

        var hasScene = SkillContainsSceneAnchoringConstraints(skillMarkdown);
        var hasHook = SkillContainsHookConstraints(skillMarkdown);
        var hasEngagement = NovelEngagementConstraints.SkillContainsEngagementConstraints(skillMarkdown);
        var hasDeAi = SkillContainsConstraints(skillMarkdown);

        if (hasScene && hasHook && hasEngagement && hasDeAi)
        {
            return null;
        }

        var parts = new List<string>();
        if (!hasScene)
        {
            parts.Add(SceneAnchoringAppendix);
        }

        if (!hasHook)
        {
            parts.Add(HookAndPacingAppendix);
        }

        if (!hasEngagement)
        {
            parts.Add(NovelEngagementConstraints.CoreEngagementAppendix);
            parts.Add(NovelEngagementConstraints.GeneralAudienceAppendix);
        }

        if (!hasDeAi)
        {
            parts.Add(DeAiFlavorAppendix);
        }

        return parts.Count == 0 ? null : string.Join("\n\n", parts);
    }
}
