namespace CyberTranslator.Core.Models;

public sealed record TranslationRecord(
    Guid Id,
    Guid UserId,
    string SourceText,
    string TranslatedText,
    string SourceLang,
    string TargetLang,
    string ModelName,
    string? VectorId,
    double? QualityScore,
    bool IsFavorite,
    DateTimeOffset CreatedAt);
