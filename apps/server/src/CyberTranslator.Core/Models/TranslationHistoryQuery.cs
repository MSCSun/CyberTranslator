namespace CyberTranslator.Core.Models;

public sealed record TranslationHistoryQuery(
    int Page = 1,
    int PageSize = 20,
    string? SourceLang = null,
    string? TargetLang = null,
    string? Keyword = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null);
