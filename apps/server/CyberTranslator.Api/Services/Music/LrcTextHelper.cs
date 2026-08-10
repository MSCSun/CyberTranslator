using CyberTranslator.Core.Media;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CyberTranslator.Api.Services.Music;

public sealed record LyricContentLine(string Text, string? SectionTag, bool IsSectionTag);

public static partial class LrcTextHelper
{
    private static readonly Regex LrcTimestampLine = LrcLineRegex();
    private static readonly Regex SectionOnly = SectionTagRegex();

    public static bool HasLrcTimestamps(string? lyrics)
    {
        if (string.IsNullOrWhiteSpace(lyrics)) return false;
        return lyrics.Split('\n').Any(line => LrcTimestampLine.IsMatch(line.Trim()));
    }

    public static IReadOnlyList<LyricContentLine> ParsePlainLyrics(string? lyrics)
    {
        if (string.IsNullOrWhiteSpace(lyrics)) return Array.Empty<LyricContentLine>();

        var result = new List<LyricContentLine>();
        string? currentSection = null;

        foreach (var raw in lyrics.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;

            var lrcMatch = LrcTimestampLine.Match(line);
            if (lrcMatch.Success)
            {
                var text = lrcMatch.Groups["text"].Value.Trim();
                if (text.Length == 0) continue;
                line = text;
            }

            var sectionMatch = SectionOnly.Match(line);
            if (sectionMatch.Success && !LooksLikeLrcMetadata(sectionMatch.Groups["label"].Value))
            {
                currentSection = sectionMatch.Groups["label"].Value.Trim();
                result.Add(new LyricContentLine($"[{currentSection}]", currentSection, true));
                continue;
            }

            result.Add(new LyricContentLine(line, currentSection, false));
        }

        return result;
    }

    public static IReadOnlyList<string> SingableLines(IReadOnlyList<LyricContentLine> lines) =>
        lines.Where(x => !x.IsSectionTag).Select(x => x.Text).ToList();

    public static string FormatLrc(IReadOnlyList<LyricContentLine> lines, IReadOnlyList<double> timestamps)
    {
        var sb = new StringBuilder();
        var timeIndex = 0;

        foreach (var line in lines)
        {
            if (line.IsSectionTag)
            {
                sb.AppendLine(line.Text);
                continue;
            }

            var time = timeIndex < timestamps.Count ? timestamps[timeIndex] : timestamps.LastOrDefault();
            sb.AppendLine($"[{FormatLrcTime(time)}]{line.Text}");
            timeIndex++;
        }

        return sb.ToString().TrimEnd();
    }

    public static string FormatLrcTime(double seconds)
    {
        if (seconds < 0) seconds = 0;
        var totalCentiseconds = (int)Math.Round(seconds * 100, MidpointRounding.AwayFromZero);
        var minutes = totalCentiseconds / 6000;
        var remainder = totalCentiseconds % 6000;
        var secs = remainder / 100;
        var cs = remainder % 100;
        return $"{minutes:00}:{secs:00}.{cs:00}";
    }

    public static IReadOnlyList<double> EstimateTimestamps(IReadOnlyList<string> lines, double durationSeconds)
    {
        return EstimateTimestampsInWindow(lines, 0, durationSeconds, durationSeconds);
    }

    public static IReadOnlyList<double> EstimateTimestampsInWindow(
        IReadOnlyList<string> lines,
        double windowStart,
        double windowEnd,
        double durationSeconds)
    {
        if (lines.Count == 0) return Array.Empty<double>();

        var start = Math.Max(0, windowStart);
        var end = windowEnd > start ? windowEnd : durationSeconds;
        if (end <= start && durationSeconds > 0) end = durationSeconds;

        if (end <= start)
        {
            return Enumerable.Range(0, lines.Count).Select(i => start + i * 2.5).ToList();
        }

        var weights = lines.Select(line => Math.Max(1, NormalizeForMatch(line).Length)).ToList();
        var totalWeight = weights.Sum();
        var span = end - start;
        var times = new double[lines.Count];
        var cursor = start;

        for (var i = 0; i < lines.Count; i++)
        {
            times[i] = cursor;
            var share = weights[i] / totalWeight * span;
            cursor += Math.Max(share, 0.35);
        }

        return times;
    }

    public static (double Start, double End) ResolveSungWindow(
        IReadOnlyList<AudioRegion> vocalRegions,
        double durationSeconds)
    {
        if (vocalRegions.Count == 0)
        {
            var intro = Math.Min(10, Math.Max(2, durationSeconds * 0.08));
            var outro = Math.Min(6, Math.Max(1, durationSeconds * 0.05));
            return (intro, Math.Max(intro + 1, durationSeconds - outro));
        }

        var start = vocalRegions.Min(r => r.StartSeconds);
        var end = vocalRegions.Max(r => r.EndSeconds);
        if (durationSeconds > 0)
        {
            end = Math.Min(durationSeconds, Math.Max(end, start + 1));
        }

        return (start, end);
    }

    public static IReadOnlyList<double> NormalizeTimestampSpan(
        IReadOnlyList<double> timestamps,
        double durationSeconds,
        double windowStart,
        double windowEnd)
    {
        if (timestamps.Count == 0 || durationSeconds <= 0) return timestamps;

        var list = timestamps.ToList();
        var first = list[0];
        var last = list[^1];

        if (last > durationSeconds - 0.2 && last > first + 0.5)
        {
            var scale = (durationSeconds - 0.35 - windowStart) / (last - first);
            for (var i = 0; i < list.Count; i++)
            {
                list[i] = windowStart + (list[i] - first) * scale;
            }
        }

        for (var i = 1; i < list.Count; i++)
        {
            if (list[i] < list[i - 1] + 0.25) list[i] = list[i - 1] + 0.25;
        }

        if (list[^1] > durationSeconds) list[^1] = Math.Max(0, durationSeconds - 0.2);
        return list;
    }

    public static IReadOnlyList<double> AlignToWhisperSegments(
        IReadOnlyList<string> lyricLines,
        IReadOnlyList<WhisperSegment> segments,
        double durationSeconds)
    {
        if (lyricLines.Count == 0) return Array.Empty<double>();
        if (segments.Count == 0) return EstimateTimestamps(lyricLines, durationSeconds);

        var times = new double[lyricLines.Count];
        var segIndex = 0;

        for (var i = 0; i < lyricLines.Count; i++)
        {
            var lyric = NormalizeForMatch(lyricLines[i]);
            var bestIndex = -1;
            var bestScore = 0d;

            for (var j = segIndex; j < Math.Min(segments.Count, segIndex + 8); j++)
            {
                var score = Similarity(lyric, NormalizeForMatch(segments[j].Text));
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIndex = j;
                }
            }

            if (bestIndex >= 0 && bestScore >= 0.18)
            {
                times[i] = segments[bestIndex].StartSeconds;
                segIndex = bestIndex + 1;
            }
            else if (segIndex < segments.Count)
            {
                times[i] = segments[segIndex].StartSeconds;
                segIndex++;
            }
            else
            {
                times[i] = i > 0 ? times[i - 1] + 2.5 : 0;
            }
        }

        for (var i = 1; i < times.Length; i++)
        {
            if (times[i] < times[i - 1]) times[i] = times[i - 1] + 0.4;
        }

        return times;
    }

    public static IReadOnlyList<double> AlignToVocalRegions(
        IReadOnlyList<string> lyricLines,
        IReadOnlyList<AudioRegion> vocalRegions,
        double durationSeconds)
    {
        if (lyricLines.Count == 0) return Array.Empty<double>();
        var (start, end) = ResolveSungWindow(vocalRegions, durationSeconds);
        return EstimateTimestampsInWindow(lyricLines, start, end, durationSeconds);
    }

    public static IReadOnlyList<LyricContentLine> BuildLinesFromWhisper(IReadOnlyList<WhisperSegment> segments)
    {
        return segments
            .Where(s => !string.IsNullOrWhiteSpace(s.Text))
            .Select(s => new LyricContentLine(s.Text.Trim(), null, false))
            .ToList();
    }

    public static IReadOnlyList<double> WhisperSegmentTimes(IReadOnlyList<WhisperSegment> segments) =>
        segments.Select(s => s.StartSeconds).ToList();

    public static (IReadOnlyList<LyricContentLine> Lines, IReadOnlyList<double> Timestamps) FromSunoTimeline(
        SunoLyricsTimelineResult timeline,
        IReadOnlyList<LyricContentLine>? existingLines = null)
    {
        if (timeline.Lines.Count > 0)
        {
            return FromSunoLineTimeline(timeline.Lines, existingLines);
        }

        if (timeline.Words.Count > 0)
        {
            return FromSunoWordTimeline(timeline.Words, existingLines);
        }

        return (Array.Empty<LyricContentLine>(), Array.Empty<double>());
    }

    public static (IReadOnlyList<LyricContentLine> Lines, IReadOnlyList<double> Timestamps) FromSunoLineTimeline(
        IReadOnlyList<SunoTimelineLine> lines,
        IReadOnlyList<LyricContentLine>? existingLines = null)
    {
        if (existingLines is { Count: > 0 })
        {
            var singable = SingableLines(existingLines);
            var timestamps = AlignToSunoLines(singable, lines);
            if (timestamps.Count > 0)
            {
                return (existingLines, timestamps);
            }
        }

        var outputLines = new List<LyricContentLine>();
        var outputTimes = new List<double>();
        string? currentSection = null;

        foreach (var line in lines)
        {
            var text = line.Text?.Trim() ?? string.Empty;
            if (text.Length == 0) continue;

            var sectionMatch = SectionOnly.Match(text);
            if (sectionMatch.Success && !LooksLikeLrcMetadata(sectionMatch.Groups["label"].Value))
            {
                currentSection = sectionMatch.Groups["label"].Value.Trim();
                outputLines.Add(new LyricContentLine($"[{currentSection}]", currentSection, true));
                continue;
            }

            outputLines.Add(new LyricContentLine(text, currentSection, false));
            outputTimes.Add(line.StartSeconds);
        }

        return (outputLines, outputTimes);
    }

    public static (IReadOnlyList<LyricContentLine> Lines, IReadOnlyList<double> Timestamps) FromSunoWordTimeline(
        IReadOnlyList<SunoTimelineWord> words,
        IReadOnlyList<LyricContentLine>? existingLines = null)
    {
        var expandedWords = ExpandSunoWords(words);
        if (existingLines is { Count: > 0 })
        {
            var singable = SingableLines(existingLines);
            var timestamps = AlignToSunoWords(singable, expandedWords);
            if (timestamps.Count > 0)
            {
                return (existingLines, timestamps);
            }
        }

        return BuildLinesFromSunoWords(expandedWords);
    }

    public static IReadOnlyList<double> AlignToSunoLines(
        IReadOnlyList<string> lyricLines,
        IReadOnlyList<SunoTimelineLine> timelineLines)
    {
        if (lyricLines.Count == 0) return Array.Empty<double>();

        var candidates = timelineLines
            .Where(x => !string.IsNullOrWhiteSpace(x.Text))
            .Select(x => new SunoMatchCandidate(x.Text.Trim(), x.StartSeconds))
            .ToList();

        return MatchLyricLinesToCandidates(lyricLines, candidates);
    }

    public static IReadOnlyList<double> AlignToSunoWords(
        IReadOnlyList<string> lyricLines,
        IReadOnlyList<SunoTimelineWord> words)
    {
        if (lyricLines.Count == 0) return Array.Empty<double>();

        var candidates = ExpandSunoWords(words)
            .Select(x => new SunoMatchCandidate(x.Word.Trim(), x.StartSeconds))
            .Where(x => x.Text.Length > 0)
            .ToList();

        return MatchLyricLinesToCandidates(lyricLines, candidates);
    }

    private static List<SunoTimelineWord> ExpandSunoWords(IReadOnlyList<SunoTimelineWord> words)
    {
        var expanded = new List<SunoTimelineWord>();
        foreach (var item in words)
        {
            var parts = (item.Word ?? string.Empty).Split('\n', StringSplitOptions.None);
            for (var i = 0; i < parts.Length; i++)
            {
                var part = parts[i].Trim();
                if (part.Length == 0) continue;
                expanded.Add(new SunoTimelineWord(part, item.StartSeconds, item.EndSeconds));
            }
        }

        return expanded;
    }

    private static (IReadOnlyList<LyricContentLine> Lines, IReadOnlyList<double> Timestamps) BuildLinesFromSunoWords(
        IReadOnlyList<SunoTimelineWord> words)
    {
        var outputLines = new List<LyricContentLine>();
        var outputTimes = new List<double>();
        string? currentSection = null;

        foreach (var word in words)
        {
            var text = word.Word?.Trim() ?? string.Empty;
            if (text.Length == 0) continue;

            var sectionMatch = SectionOnly.Match(text);
            if (sectionMatch.Success && !LooksLikeLrcMetadata(sectionMatch.Groups["label"].Value))
            {
                currentSection = sectionMatch.Groups["label"].Value.Trim();
                outputLines.Add(new LyricContentLine($"[{currentSection}]", currentSection, true));
                continue;
            }

            outputLines.Add(new LyricContentLine(text, currentSection, false));
            outputTimes.Add(word.StartSeconds);
        }

        return (outputLines, outputTimes);
    }

    private static IReadOnlyList<double> MatchLyricLinesToCandidates(
        IReadOnlyList<string> lyricLines,
        IReadOnlyList<SunoMatchCandidate> candidates)
    {
        var times = new double[lyricLines.Count];
        var candidateIndex = 0;

        for (var i = 0; i < lyricLines.Count; i++)
        {
            var lyric = NormalizeForMatch(lyricLines[i]);
            var bestIndex = -1;
            var bestScore = 0d;

            for (var j = candidateIndex; j < Math.Min(candidates.Count, candidateIndex + 12); j++)
            {
                var score = Similarity(lyric, NormalizeForMatch(candidates[j].Text));
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIndex = j;
                }
            }

            if (bestIndex >= 0 && bestScore >= 0.18)
            {
                times[i] = candidates[bestIndex].StartSeconds;
                candidateIndex = bestIndex + 1;
            }
            else if (candidateIndex < candidates.Count)
            {
                times[i] = candidates[candidateIndex].StartSeconds;
                candidateIndex++;
            }
            else
            {
                times[i] = i > 0 ? times[i - 1] + 2.5 : 0;
            }
        }

        for (var i = 1; i < times.Length; i++)
        {
            if (times[i] < times[i - 1]) times[i] = times[i - 1] + 0.35;
        }

        return times;
    }

    private sealed record SunoMatchCandidate(string Text, double StartSeconds);

    private static double SumRegionDuration(IReadOnlyList<AudioRegion> regions, double durationSeconds)
    {
        var sum = regions.Sum(r => Math.Max(0, r.EndSeconds - r.StartSeconds));
        return sum > 0 ? sum : durationSeconds;
    }

    private static bool LooksLikeLrcMetadata(string label) =>
        label.StartsWith("ti:", StringComparison.OrdinalIgnoreCase)
        || label.StartsWith("ar:", StringComparison.OrdinalIgnoreCase)
        || label.StartsWith("al:", StringComparison.OrdinalIgnoreCase)
        || label.StartsWith("by:", StringComparison.OrdinalIgnoreCase);

    private static string NormalizeForMatch(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var chars = text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray();
        return new string(chars);
    }

    private static double Similarity(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0) return 0;
        if (a.Contains(b, StringComparison.Ordinal) || b.Contains(a, StringComparison.Ordinal)) return 1;
        var maxLen = Math.Max(a.Length, b.Length);
        var distance = LevenshteinDistance(a, b);
        return 1d - distance / maxLen;
    }

    private static int LevenshteinDistance(string a, string b)
    {
        var dp = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) dp[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) dp[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                dp[i, j] = Math.Min(
                    Math.Min(dp[i - 1, j] + 1, dp[i, j - 1] + 1),
                    dp[i - 1, j - 1] + cost);
            }
        }

        return dp[a.Length, b.Length];
    }

    [GeneratedRegex(@"^\[(?<label>.+)\]$")]
    private static partial Regex SectionTagRegex();

    [GeneratedRegex(@"^\[\d{1,2}:\d{2}(?:[.:]\d{1,3})?\]\s*(?<text>.*)$")]
    private static partial Regex LrcLineRegex();
}

public sealed record AudioRegion(double StartSeconds, double EndSeconds);

