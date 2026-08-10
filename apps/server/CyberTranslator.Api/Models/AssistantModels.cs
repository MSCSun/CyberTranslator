namespace CyberTranslator.Api.Models;

public sealed record AssistantSessionItem(
    Guid Id,
    string Title,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

public sealed record AssistantMessageItem(
    Guid Id,
    Guid SessionId,
    string Role,
    string Content,
    DateTimeOffset CreatedAt);

public sealed record CreateAssistantSessionRequest(string? Title);

public sealed record UpdateAssistantSessionRequest(string Title);

public sealed record SendAssistantMessageRequest(Guid SessionId, string Content);
