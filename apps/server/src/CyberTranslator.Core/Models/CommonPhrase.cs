namespace CyberTranslator.Core.Models;

public sealed record CommonPhrase(
    Guid Id,
    Guid UserId,
    string SourceText,
    string? TranslatedText,
    string SourceLang,
    string TargetLang,
    string? Tags,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);
