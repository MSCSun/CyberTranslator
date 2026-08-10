namespace CyberTranslator.Api.Options;

public sealed class OllamaOptions
{
    public string BaseUrl { get; set; } = "http://localhost:11434";
    public string DefaultModel { get; set; } = "qwen2:7b";
    public string EmbeddingModel { get; set; } = "nomic-embed-text";

    /// <summary>
    /// 本地多模态/视觉模型（KnowledgeVision 无远程配置时回退）。
    /// 须为支持图片的模型，如 qwen2.5vl:latest、llava、minicpm-v；勿填 deepseek-r1 / qwen2 等纯文本模型。
    /// </summary>
    public string VisionModel { get; set; } = "";
}
