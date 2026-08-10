using System.Text.RegularExpressions;
using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Normalization;

internal static class NovelCharacterNormalizer
{
    private const int MaxNameLength = 80;
    private const int MaxAliasLength = 100;
    private const int MaxRoleLength = 50;

    public static CharacterOllamaResult Normalize(CharacterOllamaResult character)
    {
        var name = character.Name?.Trim() ?? string.Empty;
        var description = character.Description?.Trim() ?? string.Empty;

        if (LooksLikeBioNotName(name))
        {
            if (string.IsNullOrWhiteSpace(description))
            {
                description = name;
            }

            name = ExtractShortName(name) ?? $"角色{character.SortOrder}";
        }

        name = Truncate(name, MaxNameLength);
        if (string.IsNullOrWhiteSpace(name))
        {
            name = $"角色{character.SortOrder}";
        }

        return character with
        {
            Name = name,
            Alias = TruncateNullable(character.Alias, MaxAliasLength),
            Role = Truncate(character.Role?.Trim() is { Length: > 0 } role ? role : "配角", MaxRoleLength),
            Description = description
        };
    }

    public static CharacterProfileOllamaResult Normalize(CharacterProfileOllamaResult profile)
    {
        var name = profile.Name?.Trim() ?? string.Empty;
        var description = profile.Description?.Trim() ?? string.Empty;

        if (LooksLikeBioNotName(name))
        {
            if (string.IsNullOrWhiteSpace(description))
            {
                description = name;
            }

            name = ExtractShortName(name) ?? $"角色{profile.SortOrder}";
        }

        name = Truncate(name, MaxNameLength);
        if (string.IsNullOrWhiteSpace(name))
        {
            name = $"角色{profile.SortOrder}";
        }

        return profile with
        {
            Name = name,
            Alias = TruncateNullable(profile.Alias, MaxAliasLength),
            Role = Truncate(profile.Role?.Trim() is { Length: > 0 } role ? role : "配角", MaxRoleLength),
            Description = description
        };
    }

    public static void ApplyToEntity(NovelCharacterEntity entity)
    {
        var normalized = Normalize(new CharacterOllamaResult(
            entity.Name,
            entity.Alias,
            entity.Role ?? "配角",
            entity.Description ?? string.Empty,
            entity.Personality ?? string.Empty,
            entity.Backstory ?? string.Empty,
            entity.Appearance ?? string.Empty,
            entity.Goal ?? string.Empty,
            entity.SortOrder));

        entity.Name = normalized.Name;
        entity.Alias = normalized.Alias;
        entity.Role = normalized.Role;
        if (string.IsNullOrWhiteSpace(entity.Description))
        {
            entity.Description = normalized.Description;
        }

        entity.Alias = TruncateNullable(entity.Alias, MaxAliasLength);
        entity.Role = TruncateNullable(entity.Role, MaxRoleLength);
    }

    public static string SafeName(string? rawName, int sortOrder)
    {
        var normalized = Normalize(new CharacterOllamaResult(
            rawName ?? string.Empty,
            null,
            "配角",
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            sortOrder));
        return normalized.Name;
    }

    private static bool LooksLikeBioNotName(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (text.Length > 20)
        {
            return true;
        }

        return text.Contains('，')
            || text.Contains('。')
            || text.Contains(',')
            || text.Contains('.')
            || Regex.IsMatch(text, @"^\d+岁");
    }

    private static string? ExtractShortName(string text)
    {
        var firstSegment = text.Split('，', '。', ',', '.', '、', '；', ';')[0].Trim();
        if (firstSegment.Length is >= 2 and <= 12
            && !Regex.IsMatch(firstSegment, @"^\d+岁")
            && !firstSegment.Contains("学生")
            && !firstSegment.Contains("孤儿"))
        {
            return firstSegment;
        }

        var nameMatch = Regex.Match(text, @"^([\u4e00-\u9fa5]{2,4})");
        return nameMatch.Success ? nameMatch.Value : null;
    }

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
        {
            return value;
        }

        return value[..maxLength];
    }

    private static string? TruncateNullable(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
