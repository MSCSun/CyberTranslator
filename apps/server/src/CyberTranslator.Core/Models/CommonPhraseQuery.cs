namespace CyberTranslator.Core.Models;

public sealed record CommonPhraseQuery(
    int Page = 1,
    int PageSize = 20,
    string? SourceLang = null,
    string? TargetLang = null,
    string? Keyword = null);
