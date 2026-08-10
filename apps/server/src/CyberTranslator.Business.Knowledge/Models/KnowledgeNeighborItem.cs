namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeNeighborItem(
    Guid RelationId,
    string RelationType,
    string Direction,
    KnowledgeEntityItem Entity);
