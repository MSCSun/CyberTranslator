namespace CyberTranslator.Business.Knowledge.Options;

/// <summary>
/// 本地多模态 OCR（Ollama 视觉模型，如 qwen2.5vl）。
/// 扫描件 / 纯图片入库时优先于阿里云 OCR（可配置）。
/// </summary>
public sealed class KnowledgeLocalOcrOptions
{
    /// <summary>启用本地 VL OCR。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Ollama 视觉模型名，须已 pull（如 qwen2.5vl:latest）。</summary>
    public string Model { get; set; } = "qwen2.5vl:latest";

    /// <summary>为 true 且本地启用时，优先走本地；失败再回退阿里云（若已启用）。</summary>
    public bool PreferOverAliyun { get; set; } = true;

    public int TimeoutSeconds { get; set; } = 300;

    /// <summary>单张图 OCR 最大输出 token。</summary>
    public int MaxTokens { get; set; } = 2048;

    public double Temperature { get; set; } = 0.1;

    /// <summary>扫描 PDF / 文档最多 OCR 的页图数量。</summary>
    public int MaxImagesPerDocument { get; set; } = 40;

    /// <summary>过小图跳过（字节）。</summary>
    public int MinImageBytes { get; set; } = 2048;
}
