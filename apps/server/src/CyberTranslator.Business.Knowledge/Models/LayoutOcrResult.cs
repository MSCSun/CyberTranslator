namespace CyberTranslator.Business.Knowledge.Models;

public sealed record LayoutOcrResult(
    string Markdown,
    string Title,
    IReadOnlyList<LayoutOcrBlock> Blocks,
    string Engine);
