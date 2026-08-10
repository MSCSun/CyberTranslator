namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeRefinedQuery(
    string Raw,
    string Rewritten,
    IReadOnlyList<string> Entities,
    IReadOnlyList<string> Intents,
    IReadOnlyList<string> Synonyms,
    bool UsedAi,
    string? Error = null,
    Guid? CategoryId = null,
    string? CategoryName = null,
    double? CategoryConfidence = null);
