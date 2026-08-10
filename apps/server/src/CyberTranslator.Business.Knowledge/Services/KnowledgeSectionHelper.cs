using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Abstractions;
using System.Text.RegularExpressions;

namespace CyberTranslator.Business.Knowledge.Services;

/// <summary>
/// 中文资料常见「一、病名 / 板块…」小节切分与邻块扩展。
/// 解决：病名只在标题块、辨证/方药在后续块且不含病名的通病。
/// </summary>
public static partial class KnowledgeSectionHelper
{
    /// <summary>行首小节标题：一、湿疹（内服） / 1.xxx / （一）xxx</summary>
    [GeneratedRegex(
        @"^\s*(?:[（(]?[一二三四五六七八九十百千零〇两\d]{1,4}[）)]?[、．.\s]|板块[一二三四五六七八九十\d]+[：:])[^\n]{1,60}",
        RegexOptions.Multiline)]
    private static partial Regex SectionHeaderLine();

    public static string? ExtractLastSectionTitle(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        Match? last = null;
        foreach (Match m in SectionHeaderLine().Matches(text))
            last = m;
        return last is null ? null : NormalizeTitle(last.Value);
    }

    public static bool LooksLikeSectionHeader(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var lines = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var bodyLines = lines
            .Select(StripMetaPrefix)
            .Select(l => l.Trim())
            .Where(l => l.Length > 0)
            .ToList();
        if (bodyLines.Count == 0) return false;

        // 含「辨证：/治法：/方药」正文 → 内容块。注意：文档名里的「含辨证+治法」不能误判。
        if (bodyLines.Any(l =>
                l.Contains("辨证：", StringComparison.Ordinal) ||
                l.Contains("辨证:", StringComparison.Ordinal) ||
                l.Contains("治法：", StringComparison.Ordinal) ||
                l.Contains("治法:", StringComparison.Ordinal) ||
                l.Contains("方药：", StringComparison.Ordinal) ||
                l.Contains("方药:", StringComparison.Ordinal) ||
                l.StartsWith("方药", StringComparison.Ordinal)))
            return false;

        foreach (var line in bodyLines.Take(4))
        {
            if (line.Length is < 2 or > 48) continue;
            if (SectionHeaderLine().IsMatch(line))
                return true;
        }

        return false;
    }

    public static string PrefixSection(string content, string? sectionTitle)
    {
        if (string.IsNullOrWhiteSpace(sectionTitle)) return content;
        var title = NormalizeTitle(sectionTitle);
        if (content.Contains(title, StringComparison.OrdinalIgnoreCase))
            return content;
        if (content.Contains("【小节】", StringComparison.Ordinal))
            return content;
        return $"【小节】{title}\n{content.Trim()}";
    }

    public static string MergeHeadingPath(string? basePath, string? sectionTitle)
    {
        var b = (basePath ?? "").Trim();
        var s = string.IsNullOrWhiteSpace(sectionTitle) ? null : NormalizeTitle(sectionTitle);
        if (s is null) return b;
        if (string.IsNullOrWhiteSpace(b)) return s;
        if (b.Contains(s, StringComparison.OrdinalIgnoreCase)) return b;
        return $"{b} / {s}";
    }

    /// <summary>
    /// 从命中种子块向后（及有限向前）扩展到下一小节标题为止。
    /// </summary>
    public static HashSet<Guid> ExpandSectionNeighbors(
        IReadOnlyList<KnowledgeChunkEntityLite> ordered,
        IReadOnlyCollection<Guid> seedIds,
        int maxForward = 6,
        int maxBackward = 1)
    {
        var byId = ordered.Select((c, i) => (c, i)).ToDictionary(x => x.c.Id, x => x.i);
        var result = new HashSet<Guid>(seedIds);
        foreach (var seedId in seedIds)
        {
            if (!byId.TryGetValue(seedId, out var si)) continue;
            result.Add(ordered[si].Id);

            // 向前：仅当种子是正文、上一块是纯标题时纳入（避免湿疮标题把上一节疱疹正文当标题吞进来）
            if (maxBackward > 0 && si > 0
                && !LooksLikeSectionHeader(ordered[si].Content)
                && LooksLikeSectionHeader(ordered[si - 1].Content))
                result.Add(ordered[si - 1].Id);

            // 向后：直到下一个小节标题（不含）
            for (var step = 1; step <= maxForward && si + step < ordered.Count; step++)
            {
                var next = ordered[si + step];
                if (LooksLikeSectionHeader(next.Content))
                    break;
                result.Add(next.Id);
            }
        }

        return result;
    }

    private static string NormalizeTitle(string raw)
    {
        var t = StripMetaPrefix(raw).Trim();
        t = t.Replace("\r", "").Replace("\n", " ").Trim();
        if (t.Length > 48) t = t[..48].Trim();
        return t;
    }

    private static string StripMetaPrefix(string line)
    {
        line = line.Trim();
        foreach (var p in new[] { "【小节】", "【章节】", "【页码】", "【时间】", "【溯源】" })
        {
            if (line.StartsWith(p, StringComparison.Ordinal))
            {
                var nl = line.IndexOf('\n');
                line = nl >= 0 ? line[(nl + 1)..].Trim() : line[p.Length..].Trim();
            }
        }

        return line;
    }
}

/// <summary>检索扩展用轻量投影，避免循环引用实体层细节。</summary>
public sealed record KnowledgeChunkEntityLite(Guid Id, int ChunkIndex, string Content);
