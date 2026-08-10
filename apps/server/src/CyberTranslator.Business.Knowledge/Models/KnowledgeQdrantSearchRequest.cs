namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeQdrantSearchRequest(
    string Query,
    int? TopK = null);
