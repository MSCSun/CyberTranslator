namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeAskResult(
    string Answer,
    string Mode,
    IReadOnlyList<KnowledgeAskCitation> Citations,
    IReadOnlyList<KnowledgeChunkItem>? SearchHits = null,
    IReadOnlyList<KnowledgeEntityItem>? GraphEntities = null,
    string? GraphContext = null,
    IReadOnlyList<KnowledgeAskStep>? Steps = null,
    string? Thinking = null,
    string? AnswerModel = null);
