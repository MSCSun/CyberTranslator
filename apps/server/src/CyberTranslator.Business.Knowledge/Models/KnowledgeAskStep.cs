namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeAskStep(
    string Phase,
    string Title,
    string? Detail,
    long Ms);
