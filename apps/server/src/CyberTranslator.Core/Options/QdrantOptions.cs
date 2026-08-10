namespace CyberTranslator.Core.Options;

public sealed class QdrantOptions
{
    public bool Enabled { get; set; } = true;
    public string BaseUrl { get; set; } = "http://localhost:6333";
    public string Collection { get; set; } = "translations";
    public int VectorSize { get; set; } = 768;
    public string Distance { get; set; } = "Cosine";
    public double ScoreThreshold { get; set; } = 0.72;

    /// <summary>启动时探测/创建 collection 的 HTTP 超时（秒）。</summary>
    public int InitTimeoutSeconds { get; set; } = 10;
}
