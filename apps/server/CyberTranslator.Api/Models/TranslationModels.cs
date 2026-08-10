using CyberTranslator.Core.Models;
namespace CyberTranslator.Api.Models;

public sealed record TranslateRequest(
    string SourceText,
    string SourceLang,
    string TargetLang,
    string? ModelName);

public sealed record TranslationChunk(string Text, bool Done);

public sealed record TranslationFeedbackRequest(Guid TranslationRecordId, string CorrectedText, int? Rating, string? Comment);

public sealed record SimilarTranslationRequest(string SourceText, string SourceLang, string TargetLang, int TopK = 5);

public sealed record SimilarTranslationResult(Guid RecordId, string SourceText, string TranslatedText, double Score);
