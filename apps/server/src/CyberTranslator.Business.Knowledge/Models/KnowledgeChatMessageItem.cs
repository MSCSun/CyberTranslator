namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeChatMessageItem(
    Guid Id,
    Guid SessionId,
    string Role,
    string Content,
    string? Mode,
    IReadOnlyList<KnowledgeAskCitation>? Citations,
    IReadOnlyList<KnowledgeAskStep>? Steps,
    string? Thinking,
    string? AnswerModel,
    IReadOnlyList<KnowledgeEntityItem>? GraphEntities,
    DateTime CreatedAt);
