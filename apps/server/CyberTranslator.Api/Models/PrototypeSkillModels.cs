namespace CyberTranslator.Api.Models;

public sealed record PrototypeSkillItem(
    Guid Id,
    string Name,
    string Content,
    string? Tags,
    bool IsSystemDefault,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record CreatePrototypeSkillRequest(string Name, string Content, string? Tags);

public sealed record UpdatePrototypeSkillRequest(string Name, string Content, string? Tags);

public sealed record GeneratePrototypeSkillRequest(string Hint);

public sealed record GeneratedPrototypeSkillDraft(string Name, string Content, string? Tags);
