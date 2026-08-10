namespace CyberTranslator.Business.Knowledge.Options;

public sealed class KnowledgeGraphOptions
{
    public bool Enabled { get; set; } = true;

    /// <summary>Neo4j | SqlOnly</summary>
    public string Provider { get; set; } = "Neo4j";

    public string Uri { get; set; } = "bolt://localhost:7687";

    public string HttpUri { get; set; } = "http://localhost:7474";

    public string Username { get; set; } = "neo4j";

    public string Password { get; set; } = "KnowledgeGraph123";

    public string ExtractModel { get; set; } = "qwen2:7b";

    public string DefaultOntology { get; set; } = "general";

    /// <summary>单窗抽取最大字符数（滑窗）；亦作兼容旧 MaxExtractChars 语义上限参考。</summary>
    public int MaxExtractChars { get; set; } = 12000;

    /// <summary>滑窗大小（字符）。</summary>
    public int ExtractWindowChars { get; set; } = 8000;

    /// <summary>相邻窗重叠字符数。</summary>
    public int ExtractWindowOverlapChars { get; set; } = 1200;

    /// <summary>单文档最多抽取窗口数，防止超长文档打爆 LLM。</summary>
    public int ExtractMaxWindows { get; set; } = 6;

    /// <summary>Ask 时图谱证据块最多回灌条数。</summary>
    public int AskEvidenceChunkLimit { get; set; } = 6;

    /// <summary>入库 Ready 后是否自动入队图谱抽取。</summary>
    public bool AutoExtractOnReady { get; set; } = false;
}
