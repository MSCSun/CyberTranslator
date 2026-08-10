namespace CyberTranslator.Api.Models;

public sealed record MusicSkillItem(
    Guid Id,
    string Name,
    string Content,
    string? Tags,
    bool IsSystemDefault,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record CreateMusicSkillRequest(
    string Name,
    string Content,
    string? Tags);

public sealed record UpdateMusicSkillRequest(
    string Name,
    string Content,
    string? Tags);

public sealed record GenerateMusicSkillRequest(string Hint);

public sealed record GeneratedMusicSkillDraft(
    string Name,
    string Content,
    string? Tags);

public sealed record MusicSkillSunoHints(
    string? StyleTags,
    string? NegativeTags,
    string? Model,
    bool? Instrumental);

public sealed record SunoGenerationOptions(
    string? Model = null,
    bool? Instrumental = null,
    string? StyleTags = null,
    string? NegativeTags = null,
    string? SongTitle = null,
    string? Description = null);
