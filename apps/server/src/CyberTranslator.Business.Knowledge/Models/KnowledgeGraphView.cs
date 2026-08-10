namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeGraphView(
    Guid SpaceId,
    int NodeCount,
    int EdgeCount,
    bool Truncated,
    string Source,
    IReadOnlyList<KnowledgeGraphNodeItem> Nodes,
    IReadOnlyList<KnowledgeGraphEdgeItem> Edges);
