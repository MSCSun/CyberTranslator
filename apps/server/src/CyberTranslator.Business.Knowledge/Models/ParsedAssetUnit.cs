namespace CyberTranslator.Business.Knowledge.Models;

public sealed class ParsedAssetUnit
{
    public string UnitId { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>page | section | time_window | document</summary>
    public string Kind { get; set; } = "section";
    public string HeadingPath { get; set; } = string.Empty;
    public int? Page { get; set; }
    public int? Slide { get; set; }
    public int? StartMs { get; set; }
    public int? EndMs { get; set; }
    public string ParentContent { get; set; } = string.Empty;
    public string? Anchor { get; set; }
    public List<ParsedAssetBlock> Blocks { get; set; } = [];
}
