using System.Text.RegularExpressions;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services;

public sealed record SplitChapterResult(
    int ChapterNumber,
    string? Title,
    string Content);

public interface INovelTextPreprocessor
{
    IReadOnlyList<SplitChapterResult> SplitChapters(string text, int fallbackChunkSize);
    string CleanChapterContent(string content);
    IReadOnlyList<int> ComputeSampleChapterNumbers(int totalChapters, int firstCount, int interval, int maxAnalyze);
}

public sealed class NovelTextPreprocessor : INovelTextPreprocessor
{
    private static readonly Regex ChapterTitleRegex = new(
        @"^(?:第[零一二三四五六七八九十百千万\d]+章[^\n]{0,80}|Chapter\s+\d+[^\n]{0,80}|\d{1,4}[\s\.、:：\-]+[^\n]{0,80})$",
        RegexOptions.Multiline | RegexOptions.Compiled);

    private static readonly Regex UrlRegex = new(
        @"https?://[^\s]+|www\.[^\s]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly string[] SiteBlacklist = [
        "起点中文网", "纵横中文网", "笔趣阁", "顶点小说", "晋江文学城",
        "17K小说网", "飞卢小说网", "塔读文学", "红袖添香", "潇湘书院"
    ];

    private static readonly string[] AuthorFooterPatterns = [
        "本章完", "求收藏", "求推荐", "作者有话说", "作者说", "本章字数",
        "未完待续", "请记住本站", "最新章节", "手机用户", "天才一秒"
    ];

    private readonly NovelOptions _options;

    public NovelTextPreprocessor(IOptions<NovelOptions> options)
    {
        _options = options.Value;
    }

    public IReadOnlyList<SplitChapterResult> SplitChapters(string text, int fallbackChunkSize)
    {
        if (string.IsNullOrWhiteSpace(text))
            return Array.Empty<SplitChapterResult>();

        var chunkSize = fallbackChunkSize > 0 ? fallbackChunkSize : _options.FallbackChunkSize;
        var matches = ChapterTitleRegex.Matches(text);
        if (matches.Count < 2)
        {
            return SplitByChunkSize(text, chunkSize);
        }

        var chapters = new List<SplitChapterResult>();
        for (var i = 0; i < matches.Count; i++)
        {
            var start = matches[i].Index;
            var end = i + 1 < matches.Count ? matches[i + 1].Index : text.Length;
            var block = text[start..end].Trim();
            if (string.IsNullOrWhiteSpace(block)) continue;

            var firstLineEnd = block.IndexOf('\n');
            var titleLine = firstLineEnd >= 0 ? block[..firstLineEnd].Trim() : block.Trim();
            var body = firstLineEnd >= 0 ? block[(firstLineEnd + 1)..].Trim() : string.Empty;
            if (string.IsNullOrWhiteSpace(body) && block.Length > titleLine.Length)
            {
                body = block;
            }

            chapters.Add(new SplitChapterResult(chapters.Count + 1, titleLine, body.Length > 0 ? body : block));
        }

        return chapters.Count > 0 ? chapters : SplitByChunkSize(text, chunkSize);
    }

    public string CleanChapterContent(string content)
    {
        if (string.IsNullOrWhiteSpace(content)) return string.Empty;

        var cleaned = UrlRegex.Replace(content, string.Empty);
        foreach (var site in SiteBlacklist)
        {
            cleaned = cleaned.Replace(site, string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        cleaned = Regex.Replace(cleaned, @"={3,}|-{3,}|_{3,}|\*{3,}", string.Empty);
        cleaned = Regex.Replace(cleaned, "\n{3,}", "\n\n");

        var lines = cleaned.Split('\n');
        var cutIndex = lines.Length;
        for (var i = lines.Length - 1; i >= Math.Max(0, lines.Length - 8); i--)
        {
            var line = lines[i].Trim();
            if (line.Length == 0) continue;
            if (AuthorFooterPatterns.Any(p => line.Contains(p, StringComparison.OrdinalIgnoreCase)))
            {
                cutIndex = i;
                break;
            }
        }

        if (cutIndex < lines.Length)
        {
            cleaned = string.Join('\n', lines.Take(cutIndex));
        }

        return cleaned.Trim();
    }

    public IReadOnlyList<int> ComputeSampleChapterNumbers(int totalChapters, int firstCount, int interval, int maxAnalyze)
    {
        if (totalChapters <= 0) return Array.Empty<int>();

        var sampled = new List<int>();
        var first = Math.Max(1, firstCount);
        for (var i = 1; i <= Math.Min(first, totalChapters); i++)
        {
            sampled.Add(i);
        }

        var step = Math.Max(1, interval);
        for (var i = first + 1; i <= totalChapters; i++)
        {
            if ((i - first) % step == 1 || step == 1)
            {
                sampled.Add(i);
            }
        }

        if (maxAnalyze > 0 && sampled.Count > maxAnalyze)
        {
            sampled = sampled.Take(maxAnalyze).ToList();
        }

        return sampled.Distinct().OrderBy(x => x).ToList();
    }

    private static List<SplitChapterResult> SplitByChunkSize(string text, int chunkSize)
    {
        var chapters = new List<SplitChapterResult>();
        var index = 0;
        var chapterNo = 1;
        while (index < text.Length)
        {
            var length = Math.Min(chunkSize, text.Length - index);
            var chunk = text.Substring(index, length).Trim();
            if (!string.IsNullOrWhiteSpace(chunk))
            {
                chapters.Add(new SplitChapterResult(chapterNo, $"第{chapterNo}章", chunk));
                chapterNo++;
            }
            index += length;
        }
        return chapters;
    }
}
