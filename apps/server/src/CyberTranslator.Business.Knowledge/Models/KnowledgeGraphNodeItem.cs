namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeGraphNodeItem(
    Guid Id,
    string Type,
    string Name,
    Guid SourceId,
    int Degree,
    IReadOnlyDictionary<string, string> Props);
