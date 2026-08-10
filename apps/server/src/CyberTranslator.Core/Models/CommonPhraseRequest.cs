namespace CyberTranslator.Core.Models;

public sealed record CommonPhraseRequest(
    string SourceText,
    string? TranslatedText,
    string SourceLang,
    string TargetLang,
    string? Tags);
