namespace CyberTranslator.Business.Knowledge.Models;

public sealed record LayoutOcrBlock(
    int? Page,
    string? HeadingPath,
    string Kind,
    string Content,
    string? AssetPath,
    string? BBoxJson);
