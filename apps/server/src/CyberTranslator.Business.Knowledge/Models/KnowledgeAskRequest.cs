namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeAskRequest(
    Guid SpaceId,
    string Question,
    string Mode = "answer",
    string? Category = null,
    IReadOnlyList<string>? Tags = null,
    int? TopK = null,
    bool? UseGraph = true,
    string? AnswerModel = null,
    IReadOnlyList<KnowledgeChatTurn>? History = null,
    Guid? SessionId = null);
