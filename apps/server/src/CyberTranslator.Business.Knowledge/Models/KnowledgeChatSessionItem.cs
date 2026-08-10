namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeChatSessionItem(
    Guid Id,
    Guid SpaceId,
    string Title,
    DateTime CreatedAt,
    DateTime? UpdatedAt);
