namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeQdrantCollectionStatus(
    bool Enabled,
    bool Reachable,
    string BaseUrl,
    string Collection,
    bool CollectionExists,
    long? PointsCount,
    string? Error);
