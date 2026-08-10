namespace CyberTranslator.Business.Knowledge.Options;

public sealed class KnowledgeOptions
{
    public const string SectionName = "Knowledge";

    public string StorageRoot { get; set; } = "storage/knowledge";

    public int MaxUploadMb { get; set; } = 200;

    public int ChunkSizeChars { get; set; } = 1500;

    public int ChunkOverlapChars { get; set; } = 200;

    public int SearchTopK { get; set; } = 8;

    /// <summary>向量候选阈值（召回阶段可略低，最终以融合分过滤）。</summary>
    public double ScoreThreshold { get; set; } = 0.38;

    /// <summary>融合后最低分；低于则不返回。</summary>
    public double MinFinalScore { get; set; } = 0.42;

    /// <summary>问句含实体锚点时，术语命中分为 0 的结果最高保留比例（0=全丢）。</summary>
    public double NoTermHitKeepRatio { get; set; } = 0;

    public double FusionVectorWeight { get; set; } = 0.45;

    public double FusionTermWeight { get; set; } = 0.55;

    /// <summary>小空间（chunk≤此值）对 child 全量打分，避免漏召。</summary>
    public int InMemoryScoreMaxChunks { get; set; } = 5000;

    /// <summary>检索前用 LLM 提炼口语问句（实体/意图/改写）。</summary>
    public bool QueryRefineEnabled { get; set; } = true;

    /// <summary>问句提炼模型；空则用 ExtractModel。</summary>
    public string QueryRefineModel { get; set; } = "";

    /// <summary>提炼超时（秒）。</summary>
    public int QueryRefineTimeoutSeconds { get; set; } = 12;

    /// <summary>短且规则已抽出实体、非口语套话时跳过 AI。</summary>
    public bool QueryRefineSkipSimple { get; set; } = true;

    public int QueryRefineSimpleMaxChars { get; set; } = 12;

    /// <summary>
    /// 自动归类作为硬过滤的最低置信度；低于则全空间检索（避免误分类导致有资料查不出）。
    /// 用户手动选类别不受此限制。
    /// </summary>
    public double AutoCategoryMinConfidence { get; set; } = 0.75;

    /// <summary>
    /// 自动归类过滤后命中为 0 时，是否回退到全空间再检索一次。
    /// </summary>
    public bool AutoCategoryEmptyFallback { get; set; } = true;

    public string ExtractModel { get; set; } = "qwen2:7b";

    public string AnswerModel { get; set; } = "qwen2:7b";

    public string QdrantCollection { get; set; } = "knowledge_chunks";

    public int UrlFetchTimeoutSeconds { get; set; } = 30;

    public int UrlMaxBytes { get; set; } = 2_000_000;

    /// <summary>逗号分隔允许抓取的主机名；空则仅允许用户提交的 URL 主机自身（单页）。</summary>
    public string UrlHostAllowlist { get; set; } = "";

    public int CrawlDefaultMaxDepth { get; set; } = 1;

    public int CrawlDefaultMaxPages { get; set; } = 20;

    /// <summary>LibreOffice soffice 路径；用于 .doc/.xls/.ppt 自动转 OOXML。</summary>
    public string? LibreOfficePath { get; set; }

    /// <summary>可选 ffmpeg；音视频抽轨。空则回退 Drama:FfmpegPath / PATH。</summary>
    public string? FfmpegPath { get; set; }

    /// <summary>是否对音视频尝试 Whisper 转写（需配置 Music Whisper）。</summary>
    public bool EnableMediaTranscription { get; set; } = true;

    /// <summary>音视频父块时间窗（毫秒），默认 3 分钟。</summary>
    public int MediaParentWindowMs { get; set; } = 180_000;

    public string QdrantMultimodalCollection { get; set; } = "knowledge_multimodal";

    /// <summary>本地 Ollama 多模态 OCR（如 qwen2.5vl）。</summary>
    public KnowledgeLocalOcrOptions LocalOcr { get; set; } = new();

    /// <summary>阿里云市场通用 OCR（APPCODE）。本地失败时可回退。</summary>
    public KnowledgeAliyunOcrOptions AliyunOcr { get; set; } = new();

    public KnowledgeMultimodalEmbedOptions MultimodalEmbed { get; set; } = new();

    public KnowledgeImageCaptionOptions ImageCaption { get; set; } = new();

    public KnowledgeGraphOptions Graph { get; set; } = new();
}
