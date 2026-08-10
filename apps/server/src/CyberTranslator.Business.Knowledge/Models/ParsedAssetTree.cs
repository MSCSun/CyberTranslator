namespace CyberTranslator.Business.Knowledge.Models;

public sealed class ParsedAssetTree
{
    public string Title { get; set; } = string.Empty;
    public string? LanguageHint { get; set; }
    public string FullText { get; set; } = string.Empty;
    public string ParseEngine { get; set; } = "native";
    public string PrimaryModality { get; set; } = "text";
    public List<ParsedAssetUnit> Units { get; set; } = [];
}
