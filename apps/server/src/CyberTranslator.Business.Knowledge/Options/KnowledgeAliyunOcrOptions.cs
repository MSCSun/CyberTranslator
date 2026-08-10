namespace CyberTranslator.Business.Knowledge.Options;

/// <summary>
/// 阿里云市场通用 OCR（cmapi020020 / ocr_general）。
/// 鉴权：Authorization APPCODE；AppKey/AppSecret 预留签名认证。
/// 官方示例：host=tysbgpu.market.alicloudapi.com path=/api/predict/ocr_general
/// </summary>
public sealed class KnowledgeAliyunOcrOptions
{
    public bool Enabled { get; set; } = false;

    public string AppKey { get; set; } = "";

    public string AppSecret { get; set; } = "";

    public string AppCode { get; set; } = "";

    /// <summary>官网示例：https://tysbgpu.market.alicloudapi.com</summary>
    public string Host { get; set; } = "https://tysbgpu.market.alicloudapi.com";

    /// <summary>官网示例：/api/predict/ocr_general</summary>
    public string Path { get; set; } = "/api/predict/ocr_general";

    public int TimeoutSeconds { get; set; } = 120;

    /// <summary>OCR 失败时是否仍尝试 native 文本解析结果。</summary>
    public bool FallbackNative { get; set; } = true;

    /// <summary>configure.output_prob</summary>
    public bool OutputProb { get; set; } = true;

    /// <summary>configure.output_keypoints</summary>
    public bool OutputKeypoints { get; set; } = false;

    /// <summary>configure.skip_detection</summary>
    public bool SkipDetection { get; set; } = false;

    /// <summary>configure.dir_assure</summary>
    public bool DirAssure { get; set; } = false;

    /// <summary>扫描 PDF 最多 OCR 的页图数量。</summary>
    public int MaxImagesPerDocument { get; set; } = 40;

    /// <summary>过小图跳过（字节）。</summary>
    public int MinImageBytes { get; set; } = 2048;
}
