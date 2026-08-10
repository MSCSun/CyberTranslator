namespace CyberTranslator.Core.Llm;

/// <summary>
/// LLM 客户端抽象 —— 统一 Ollama 和远程 OpenAI 兼容 API 的调用接口。
/// 实现类负责具体的 HTTP 协议差异（Ollama /chat vs OpenAI /chat/completions）。
/// </summary>
public interface ILLMClient
{
    /// <summary>
    /// 发送提示词并获取完整文本响应。
    /// </summary>
    Task<string> SendAsync(
        string prompt,
        bool jsonMode,
        CancellationToken ct,
        string? model = null,
        double? temperature = null,
        int? maxTokens = null);

    /// <summary>
    /// 流式生成 —— 逐块输出文本。
    /// </summary>
    IAsyncEnumerable<string> StreamAsync(
        string prompt,
        CancellationToken ct,
        string? model = null,
        bool jsonMode = false,
        double? temperature = null,
        int? maxTokens = null);

    /// <summary>
    /// 带图片的多模态对话（OpenAI image_url / Ollama chat images）。
    /// </summary>
    Task<string> SendWithImagesAsync(
        string prompt,
        IReadOnlyList<VisionImageInput> images,
        CancellationToken ct,
        string? model = null,
        double? temperature = null,
        int? maxTokens = null);
}

