namespace CyberTranslator.Core.Llm;

/// <summary>AI 模型配置用途，用于按模块路由到不同供应商。</summary>
public static class ModelPurpose
{
    public const string Translation = "Translation";
    public const string Writing = "Writing";
    public const string Assistant = "Assistant";
    public const string Music = "Music";
    public const string Drama = "Drama";
    public const string DramaScript = "DramaScript";
    public const string DramaStoryboard = "DramaStoryboard";
    public const string DramaCharacter = "DramaCharacter";
    public const string UiPrototype = "UiPrototype";
    public const string Knowledge = "Knowledge";
    public const string KnowledgeVision = "KnowledgeVision";

    public static IReadOnlyList<(string Code, string Label, string Description)> All { get; } =
    [
        (Translation, "翻译", "实时翻译、历史记录等翻译助手功能"),
        (Writing, "写作", "AI 写作、参考库解析、章节生成等"),
        (Assistant, "AI 助手", "全局 AI 助手对话"),
        (Music, "音乐", "AI 音乐歌词、风格 Prompt 等文本辅助"),
        (Drama, "漫剧（兼容）", "未细分时的漫剧默认 LLM，子用途可回退到此"),
        (DramaScript, "漫剧·剧本", "AI 漫剧剧本创作"),
        (DramaStoryboard, "漫剧·分镜", "AI 漫剧脚本与分镜细化"),
        (DramaCharacter, "漫剧·人物", "AI 漫剧人物表润色与情绪版文案"),
        (UiPrototype, "UI 原型", "根据想法生成 HTML/CSS 界面原型（推荐 DeepSeek）"),
        (Knowledge, "知识库", "知识库问答、梳理与引用生成（可配远程或回退本地 Ollama）"),
        (KnowledgeVision, "知识库·插图描述", "资料入库时对插图做多模态描述（需视觉模型，如 GPT-4o / Qwen-VL / llava）"),
    ];

    public static bool IsValid(string? purpose) =>
        !string.IsNullOrWhiteSpace(purpose) &&
        All.Any(x => x.Code.Equals(purpose.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string Normalize(string? purpose) =>
        IsValid(purpose) ? purpose!.Trim() : Writing;

    /// <summary>漫剧子用途无配置时回退到 Drama，再回退到 Writing。</summary>
    public static string DramaFallbackChain(string? purpose)
    {
        var normalized = Normalize(purpose);
        return normalized switch
        {
            DramaScript or DramaStoryboard or DramaCharacter or Drama => normalized,
            _ => Drama
        };
    }

    public static bool IsDramaPurpose(string? purpose)
    {
        var p = Normalize(purpose);
        return p is Drama or DramaScript or DramaStoryboard or DramaCharacter;
    }

    /// <summary>按用途返回推荐/最低 HTTP 超时（秒）。长章节流式生成需更长时间。</summary>
    public static int DefaultTimeoutSeconds(string? purpose, bool enableThinking = false) =>
        Normalize(purpose) switch
        {
            Translation => 120,
            Assistant => 180,
            Music => 300,
            Knowledge => 600,
            KnowledgeVision => 180,
            Drama or DramaScript or DramaStoryboard or DramaCharacter => 900,
            UiPrototype => 600,
            _ => enableThinking ? 900 : 600
        };

    public static int MinimumTimeoutSeconds(string? purpose, bool enableThinking = false) =>
        DefaultTimeoutSeconds(purpose, enableThinking);
}

