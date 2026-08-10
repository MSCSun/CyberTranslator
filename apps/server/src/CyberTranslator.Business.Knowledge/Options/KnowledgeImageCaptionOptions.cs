namespace CyberTranslator.Business.Knowledge.Options;

public sealed class KnowledgeImageCaptionOptions
{
    /// <summary>是否抽取文档插图并用视觉模型描述。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>单文档最多处理的插图数。</summary>
    public int MaxImagesPerDocument { get; set; } = 40;

    /// <summary>过小图（字节）视为图标/装饰，跳过。</summary>
    public int MinImageBytes { get; set; } = 3072;

    /// <summary>单张描述最大输出 token。</summary>
    public int MaxTokens { get; set; } = 512;
}
