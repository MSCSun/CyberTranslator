namespace CyberTranslator.Api.Options;

public sealed class NovelOptions
{
    public string StorageRoot { get; set; } = "storage/novel";
    public string DefaultModel { get; set; } = "deepseek-r1:8b";
    public string AnalysisModel { get; set; } = "deepseek-r1:8b";
    public int MaxReferenceFileSizeMb { get; set; } = 10;
    public int DefaultChapterCount { get; set; } = 20;
    public int MaxChapterCount { get; set; } = 2000;
    public int GenerateContentConcurrency { get; set; } = 1;
    public int SampleFirstChapterCount { get; set; } = 30;
    public int SampleInterval { get; set; } = 10;
    public int MaxChaptersToAnalyze { get; set; } = 200;
    /// <summary>参考库章节采样分析并发数（1=逐章流式输出，&gt;1=批量并发以缩短总耗时）</summary>
    public int ChapterAnalysisConcurrency { get; set; } = 3;
    public int FallbackChunkSize { get; set; } = 3000;
}
