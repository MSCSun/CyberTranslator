namespace CyberTranslator.Api.Models;

public sealed record ShortStorySkillItem(
    Guid Id,
    string Name,
    string Content,
    string? Tags,
    bool IsSystemDefault,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record CreateShortStorySkillRequest(
    string Name,
    string Content,
    string? Tags);

public sealed record UpdateShortStorySkillRequest(
    string Name,
    string Content,
    string? Tags);

public sealed record ShortStorySkillCombinePreviewRequest(
    Guid[] SkillIds);

public sealed record ShortStorySkillCombinePreviewResult(
    string CombinedContent);

public sealed record GenerateShortStorySkillRequest(string Hint);

public sealed record GeneratedShortStorySkillDraft(string Name, string Content, string? Tags);
