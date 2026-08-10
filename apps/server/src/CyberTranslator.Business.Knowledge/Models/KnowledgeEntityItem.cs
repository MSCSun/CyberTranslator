namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeEntityItem(
    Guid Id,
    Guid SourceId,
    string Type,
    string Name,
    IReadOnlyDictionary<string, string> Props,
    Guid? EvidenceChunkId,
    int RelationCount);
