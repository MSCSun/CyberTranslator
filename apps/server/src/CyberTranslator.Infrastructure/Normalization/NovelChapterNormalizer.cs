using System.Text.RegularExpressions;
using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Normalization;

internal static partial class NovelChapterNormalizer
{
    public const int MaxTitleLength = 200;
    private const int ShortTitleLength = 48;

    [GeneratedRegex(@"^(结尾|开篇|引子|本章|章节小结|概要|续|钩子)[：:\s]+", RegexOptions.Compiled)]
    private static partial Regex AiStructuralPrefixRegex();

    [GeneratedRegex(@"^结尾[：:\s]*", RegexOptions.Compiled)]
    private static partial Regex EndingPrefixRegex();

    public static ChapterOllamaResult Normalize(ChapterOllamaResult chapter)
    {
        var title = chapter.Title?.Trim() ?? string.Empty;
        var description = chapter.Description?.Trim() ?? string.Empty;

        title = StripAiStructuralPrefixes(title);

        if (EndingPrefixRegex().IsMatch(chapter.Title?.Trim() ?? string.Empty)
            || title.StartsWith("结尾", StringComparison.Ordinal))
        {
            var tail = EndingPrefixRegex().Replace(chapter.Title?.Trim() ?? string.Empty, string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(tail))
            {
                description = string.IsNullOrWhiteSpace(description)
                    ? tail
                    : $"{tail}\n{description}";
            }
            title = string.Empty;
        }

        if (string.IsNullOrWhiteSpace(description) && LooksLikeSummaryNotTitle(title))
        {
            description = title;
            title = string.Empty;
        }

        title = SanitizeTitleText(title);

        if (IsInvalidTitle(title) && !string.IsNullOrWhiteSpace(description))
        {
            if (!description.Contains(title, StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(title))
            {
                description = $"{title} {description}".Trim();
            }
            title = DeriveTitleFromDescription(description, chapter.ChapterNumber);
        }
        else if (string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(description))
        {
            title = DeriveTitleFromDescription(description, chapter.ChapterNumber);
        }
        else if (LooksLikeSummaryNotTitle(title))
        {
            if (string.IsNullOrWhiteSpace(description))
            {
                description = title;
            }
            else if (!description.Contains(title, StringComparison.Ordinal))
            {
                description = $"{title}\n{description}";
            }

            title = DeriveTitleFromDescription(description, chapter.ChapterNumber);
        }

        title = SanitizeTitleText(title);
        if (IsInvalidTitle(title))
        {
            title = DeriveTitleFromDescription(description, chapter.ChapterNumber);
        }
        if (IsInvalidTitle(title))
        {
            title = $"第{chapter.ChapterNumber}章";
        }

        description = StripAiStructuralPrefixes(description);

        return chapter with
        {
            Title = Truncate(title, MaxTitleLength),
            Description = string.IsNullOrWhiteSpace(description) ? string.Empty : description
        };
    }

    public static void ApplyToEntity(NovelChapterEntity entity)
    {
        var normalized = Normalize(new ChapterOllamaResult(
            entity.ChapterNumber,
            entity.Title ?? string.Empty,
            entity.Description ?? string.Empty));
        entity.Title = normalized.Title;
        entity.Description = normalized.Description;
    }

    /// <summary>将模型返回的条目按顺序映射到目标章节号，避免跳章。</summary>
    public static List<ChapterOllamaResult> RemapToTargetNumbers(
        IReadOnlyList<ChapterOllamaResult> parsed,
        IReadOnlyList<int> targetNumbers)
    {
        if (targetNumbers.Count == 0)
        {
            return [];
        }

        var usable = parsed
            .Where(c => !string.IsNullOrWhiteSpace(c.Title) || !string.IsNullOrWhiteSpace(c.Description))
            .ToList();

        usable = AbsorbTrailingDescriptionFragments(usable, targetNumbers.Count);

        var byNumber = usable
            .GroupBy(c => c.ChapterNumber)
            .Where(g => targetNumbers.Contains(g.Key))
            .ToDictionary(g => g.Key, g => g.First());

        var useExplicitNumbers = byNumber.Count >= Math.Min(usable.Count, targetNumbers.Count) / 2;
        var sequential = useExplicitNumbers
            ? usable.Where(c => !byNumber.ContainsKey(c.ChapterNumber)).ToList()
            : usable.ToList();
        var seqIndex = 0;

        var result = new List<ChapterOllamaResult>();
        foreach (var target in targetNumbers)
        {
            ChapterOllamaResult chapter;
            if (useExplicitNumbers && byNumber.TryGetValue(target, out var matched))
            {
                chapter = matched with { ChapterNumber = target };
            }
            else if (seqIndex < sequential.Count)
            {
                chapter = sequential[seqIndex++] with { ChapterNumber = target };
            }
            else
            {
                break;
            }

            result.Add(Normalize(chapter));
        }

        return result;
    }

    /// <summary>模型常把简介拆到数组末尾；将纯简介条目回填到前面缺简介的章节。</summary>
    private static List<ChapterOllamaResult> AbsorbTrailingDescriptionFragments(
        IReadOnlyList<ChapterOllamaResult> usable,
        int targetCount)
    {
        if (usable.Count <= targetCount)
        {
            return usable.ToList();
        }

        var head = usable.Take(targetCount).Select(c => c with { }).ToList();
        var tail = usable.Skip(targetCount).ToList();
        var orphanDescriptions = tail
            .Select(c => c.Description?.Trim() ?? string.Empty)
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .ToList();

        if (orphanDescriptions.Count == 0)
        {
            return head;
        }

        var descIndex = 0;
        for (var i = 0; i < head.Count && descIndex < orphanDescriptions.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(head[i].Title) && string.IsNullOrWhiteSpace(head[i].Description))
            {
                head[i] = head[i] with { Description = orphanDescriptions[descIndex++] };
            }
        }

        return head;
    }

    private static bool LooksLikeSummaryNotTitle(string title)
    {
        if (title.Length <= ShortTitleLength && !title.Contains('。') && !title.Contains('；'))
        {
            return IsInvalidTitle(title);
        }

        if (title.Contains('。') || title.Contains('；') || title.Contains('，') && title.Length > 24)
        {
            return true;
        }

        return title.Length > MaxTitleLength / 2;
    }

    private static bool IsInvalidTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return true;
        var t = SanitizeTitleText(title);
        if (string.IsNullOrWhiteSpace(t)) return true;
        if (t.Length <= 1) return true;

        if (t.StartsWith("结尾", StringComparison.Ordinal)) return true;

        ReadOnlySpan<string> blocked = ["开篇", "引子", "完结", "序幕", "终章", "尾声", "续", "钩子", "本章"];
        foreach (var word in blocked)
        {
            if (string.Equals(t, word, StringComparison.Ordinal)) return true;
        }

        return false;
    }

    private static string StripAiStructuralPrefixes(string text)
    {
        var t = text.Trim();
        for (var i = 0; i < 3; i++)
        {
            var next = AiStructuralPrefixRegex().Replace(t, string.Empty).Trim();
            if (next == t) break;
            t = next;
        }
        return t;
    }

    private static string SanitizeTitleText(string title)
    {
        var t = StripAiStructuralPrefixes(title);
        t = t.TrimStart('，', ',', '、', '.', '。', '：', ':', '-', '—', ' ');
        return t.Trim();
    }

    private static string DeriveTitleFromDescription(string description, int chapterNumber)
    {
        var text = StripAiStructuralPrefixes(description.Trim());
        if (string.IsNullOrWhiteSpace(text))
        {
            return $"第{chapterNumber}章";
        }

        foreach (var separator in new[] { "——", "—", "：", ":", "。", "；", ";", "，", "," })
        {
            var index = text.IndexOf(separator, StringComparison.Ordinal);
            if (index is < 4 or > 20) continue;
            var candidate = SanitizeTitleText(text[..index]);
            if (!IsInvalidTitle(candidate) && candidate.Length is >= 2 and <= 16)
            {
                return candidate;
            }
        }

        if (text.Length <= 16 && !IsInvalidTitle(text))
        {
            return text;
        }

        var compact = Truncate(text, 12).TrimEnd('。', '，', ',', '；', ';', '：', ':', '—', '-', ' ');
        return !IsInvalidTitle(compact) && compact.Length >= 2 ? compact : $"第{chapterNumber}章";
    }

    private static string Truncate(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        return value[..maxLength].TrimEnd() + "…";
    }
}
