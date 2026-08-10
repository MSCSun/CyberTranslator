namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeGraphStatusItem(
    bool Enabled,
    string Provider,
    bool Neo4jReachable,
    string HttpUri,
    string? Error = null);
