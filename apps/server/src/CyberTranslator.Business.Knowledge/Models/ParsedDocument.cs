namespace CyberTranslator.Business.Knowledge.Models;

public sealed record ParsedDocument(
    string Title,
    string Text,
    string? LanguageHint,
    IReadOnlyList<(string Anchor, string Section)>? Sections = null);
