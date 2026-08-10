namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeExtractResult(
    string Title,
    string Category,
    IReadOnlyList<string> Tags,
    string Summary,
    IReadOnlyList<string> Entities,
    string Language);
