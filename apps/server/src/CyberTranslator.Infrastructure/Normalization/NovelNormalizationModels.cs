namespace CyberTranslator.Infrastructure.Normalization;

public sealed record CharacterOllamaResult(
    string Name,
    string? Alias,
    string Role,
    string Description,
    string Personality,
    string Backstory,
    string Appearance,
    string Goal,
    int SortOrder);

public sealed record CharacterProfileOllamaResult(
    string Name,
    string? Alias,
    string Role,
    string Description,
    string Personality,
    string Backstory,
    string Appearance,
    string Goal,
    string SpeakingStyle,
    string HabitualActions,
    string Relationships,
    string PlotState,
    int SortOrder);

public sealed record ChapterOllamaResult(
    int ChapterNumber,
    string Title,
    string Description);
