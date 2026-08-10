namespace CyberTranslator.Business.Knowledge.Models;

public sealed record CreateKnowledgeChatSessionRequest(Guid SpaceId, string? Title = null);
