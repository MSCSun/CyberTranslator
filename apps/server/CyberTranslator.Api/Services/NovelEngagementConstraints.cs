namespace CyberTranslator.Api.Services;

/// <summary>爽点节拍与主角代入感约束；按男频/女频/通用切换侧重点。</summary>
internal static class NovelEngagementConstraints
{
    public const string SectionHeading = "## 爽点 · 代入感";

    public static string GetAudienceLabel(int audienceGender)
        => audienceGender switch
        {
            1 => "男频",
            2 => "女频",
            _ => "通用"
        };

    public static string CoreEngagementAppendix => $"""
        {SectionHeading}

        ### 压抑-释放节拍（每章至少 2 轮）
        - **压抑**：主角遭遇具体阻碍（羞辱、失利、误会、资源被夺、关系破裂）——写清**可见细节**，让读者替主角不平。
        - **释放**：反击苗头、底牌露头、盟友站队、对手吃瘪、局面逆转——释放必须来自**具体事件**，禁止旁白总结「他终于爽了」。
        - **再压或悬念**：释放后立刻抛新危机/新误会/更大对手，章末卡住。

        ### 代入感 · 贴近主角视角
        - 叙事**锚定主角当下感知**：只写主角此刻能看见、听见、触到、闻到、想到的内容；禁止全知旁白替读者下结论。
        - 情绪用**身体反应**呈现（喉头发紧、指尖发麻、胃往下沉、耳根发烫），少用「他感到很难过/愤怒」。
        - 每个场景先答：**我是谁、在哪、要干什么、拦我的是什么**——再写动作与对话。
        - 对话必须带**立场与压迫**：每句话要么施压、要么反击、要么暴露信息，禁止礼貌寒暄解释世界观。
        """;

    public static string MaleAudienceAppendix => """
        ### 男频爽点侧重
        - 优先爽点类型：逆袭打脸、实力碾压、权谋反杀、金手指/底牌兑现、反派当众吃瘪、制度/规则碾压旧秩序。
        - 压抑要**够具体**（被嘲讽的台词、被踩的物件、被剥夺的资源），释放要**够痛快**（一句话噎住对方、一招翻盘、证据甩脸）。
        - 避免无代价开挂；爽点来自**铺垫后的爆发**，不是突然降神。
        """;

    public static string FemaleAudienceAppendix => """
        ### 女频爽点侧重
        - 优先爽点类型：情感张力释放、虐后甜、被偏爱/护短、女主成长反杀、关系反转、误会解开、尊严 reclaimed。
        - 压抑侧重**情感与处境**（被误解、被辜负、被轻视、被迫妥协），释放侧重**关系变化与选择**（一句戳心真话、一个保护动作、一次果断离开/回击）。
        - 甜与虐须**交替**，释放后留余韵或小悬念，避免空洞撒糖或纯虐无出口。
        """;

    public static string GeneralAudienceAppendix => """
        ### 通用爽点侧重
        - 爽点类型灵活：逆袭、情感释放、悬疑揭露、关系反转、小胜积累均可；每章至少 1 次「读者替主角松一口气或拍案」的节拍。
        - 压抑与释放均衡，避免纯打斗或纯抒情；节拍落地到**具体动作/对话/物件**。
        """;

    public static string BuildEngagementAppendix(int audienceGender)
        => CoreEngagementAppendix + "\n\n" + (audienceGender switch
        {
            1 => MaleAudienceAppendix,
            2 => FemaleAudienceAppendix,
            _ => GeneralAudienceAppendix
        });

    public static string BuildChapterGenerationBlock(int audienceGender)
        => $"""
        【爽点 · 代入感（{GetAudienceLabel(audienceGender)}）】
        15. 每章至少 2 轮「压抑→释放」：压抑写具体委屈/阻碍，释放用具体事件（打脸/逆转/护短/证据），禁止旁白宣布爽感。
        16. 全程贴近主角视角与感官，情绪用身体细节呈现；禁止全知旁白与抽象心理判断。
        17. {GetAudienceEngagementOneLiner(audienceGender)}
        """;

    public static string BuildPolishEngagementBlock(int audienceGender)
        => $"""
        12. 强化爽点节拍：找出平淡段落，补足「压抑→释放」；释放须具体可感，禁止总结式爽感。
        13. 收紧到主角视角：删全知旁白，改为主角当下所见所感；情绪改身体反应。
        14. {GetAudiencePolishOneLiner(audienceGender)}
        """;

    public static string BuildPolishPreset(int audienceGender, bool shortStory = false)
    {
        var pacing = shortStory ? "每 300~500 字" : "每 600~800 字";
        var opening = shortStory ? "前 150 字" : "开篇 200~300 字";
        var audience = GetAudienceLabel(audienceGender);
        var focus = audienceGender switch
        {
            1 => "逆袭打脸/实力碾压/反派吃瘪；压抑写具体羞辱与资源被夺，释放写当众逆转或底牌兑现。",
            2 => "情感张力/虐后甜/被偏爱护短/女主反杀；压抑写误解与委屈细节，释放写关系转折或尊严 reclaimed。",
            _ => "逆袭或情感释放均可；每章至少一轮让读者替主角「松一口气或拍案」的具体事件。"
        };
        return $"""
【爽点强化润色 · {audience}】
1. {opening}内：主角具体困境 + 让读者代入的憋屈/不安细节；尽快给出第一次小释放或强悬念。
2. 全文至少 2 轮「压抑→释放」；{pacing} 推进一个爽点或强悬念节拍。
3. {focus}
4. 视角贴近主角：删全知旁白，情绪改身体反应（喉紧、手抖、耳根热）；对话删寒暄，每句施压或反击。
5. 章末用未完成的具体动作/危机卡住，禁止感叹句总结。
""".Trim();
    }

    public static string BuildFrameworkAudienceSection(int audienceGender)
        => $"""
【受众与爽点策略 · {GetAudienceLabel(audienceGender)}】
{BuildAudienceSpecificAppendix(audienceGender)}
framework_markdown 须包含「{SectionHeading}」小节，写明本书核心爽点类型与压抑-释放节奏策略。
""";

    public static string BuildFrameworkChapterDescriptionRule(int audienceGender)
        => $"""
8. 每一章 chapters[].description **必须**按以下结构撰写（保留为一段中文，用分号或换行分隔各小节）：
   - 【爽点类型】本章主爽点（如逆袭打脸/情感虐甜/权谋碾压/悬疑揭露等，符合{GetAudienceLabel(audienceGender)}侧重）
   - 【章内节拍】压抑1（具体事件）→ 小释放（具体事件）→ 压抑2或悬念 → 章末钩子（具体未完成动作）
   - 【开篇钩子】第一句的场景+冲突/异常
   - 【章末钩子】具体危机或未完成动作（禁止空泛预告）
   第 1 章另须写清 300 字内核心疑问；禁止只写「主角继续冒险」等空泛描述。
""";

    public static string BuildChapterSkillEngagementHint(int audienceGender)
        => $"""
        10. **爽点设计**（{GetAudienceLabel(audienceGender)}）：列出本章 2~3 个爽点/压抑点，标注「压抑→释放」顺序与具体落地方式（台词/动作/物件）。
        11. **代入感**：本章主角核心目标与最怕失去什么；须出现的身体感受/视角限制提醒。
        """;

    public static bool SkillContainsEngagementConstraints(string? skillMarkdown)
        => !string.IsNullOrWhiteSpace(skillMarkdown)
           && skillMarkdown.Contains(SectionHeading, StringComparison.Ordinal);

    private static string GetAudienceEngagementOneLiner(int audienceGender)
        => audienceGender switch
        {
            1 => "男频优先：逆袭打脸、实力碾压、反派吃瘪；释放靠具体事件，不靠旁白。",
            2 => "女频优先：情感张力、虐后甜、被偏爱/护短；释放靠关系变化与选择。",
            _ => "每章至少一次让读者替主角松一口气或拍案的具体爽点事件。"
        };

    private static string GetAudiencePolishOneLiner(int audienceGender)
        => audienceGender switch
        {
            1 => "男频向：补足打脸与碾压瞬间，让反派/对手的难堪可见可闻。",
            2 => "女频向：补足情感张力与释放瞬间，让关系转折落在具体动作/台词。",
            _ => "补足读者可感的爽点瞬间，避免平淡过渡。"
        };

    private static string BuildAudienceSpecificAppendix(int audienceGender)
        => audienceGender switch
        {
            1 => MaleAudienceAppendix,
            2 => FemaleAudienceAppendix,
            _ => GeneralAudienceAppendix
        };
}
