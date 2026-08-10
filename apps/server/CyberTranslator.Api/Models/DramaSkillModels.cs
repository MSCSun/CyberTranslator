namespace CyberTranslator.Api.Models;

public sealed record DramaSkillItem(
    Guid Id,
    string Name,
    string Content,
    string? Tags,
    bool IsSystemDefault,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record CreateDramaSkillRequest(string Name, string Content, string? Tags);

public sealed record UpdateDramaSkillRequest(string Name, string Content, string? Tags);

public sealed record GenerateDramaSkillRequest(string Hint);

public sealed record GeneratedDramaSkillDraft(string Name, string Content, string? Tags);

public sealed record DramaSkillVisualHints(
    string? VisualStylePrefix,
    string? PacingHint,
    string? AspectRatio);
