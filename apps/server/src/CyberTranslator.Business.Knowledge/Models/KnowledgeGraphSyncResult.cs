namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeGraphSyncResult(
    Guid SpaceId,
    int EntityCount,
    int RelationCount,
    bool Neo4jSynced,
    string Message);
