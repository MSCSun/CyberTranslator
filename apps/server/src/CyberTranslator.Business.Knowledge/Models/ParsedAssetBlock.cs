namespace CyberTranslator.Business.Knowledge.Models;

public sealed class ParsedAssetBlock
{
    public string BlockId { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>text | image | ocr | transcript | audio | video</summary>
    public string Modality { get; set; } = "text";
    public string Content { get; set; } = string.Empty;
    public string? AssetPath { get; set; }
    public string? BBoxJson { get; set; }
    public int? StartMs { get; set; }
    public int? EndMs { get; set; }
    public string? CaptionHint { get; set; }
}
