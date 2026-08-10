using System.Text;
using System.Text.Json;
using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services;

public interface INovelSensitiveWordChecker
{
    IReadOnlyList<SensitiveWordHitItem> Scan(string text);
    SensitiveWordCatalogInfo GetCatalogInfo();
    IReadOnlyDictionary<string, string> GetWordPresets();
    string? GetCategoryDefaultReplacement(string categoryId);
    string? ResolveCanonicalWord(string matchedWord);
}

public sealed class NovelSensitiveWordChecker : INovelSensitiveWordChecker
{
    private const int SnippetRadius = 24;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ILogger<NovelSensitiveWordChecker> _logger;
    private readonly object _sync = new();
    private readonly string _configPath;
    private DateTime _configLoadedAt = DateTime.MinValue;
    private IReadOnlyList<SensitiveWordEntry>? _entries;
    private SensitiveWordCatalogInfo? _catalogInfo;
    private IReadOnlyDictionary<string, string>? _wordPresets;
    private IReadOnlyDictionary<string, string>? _categoryReplacements;
    private IReadOnlyDictionary<string, string>? _aliasToCanonical;

    public NovelSensitiveWordChecker(
        IHostEnvironment hostEnvironment,
        ILogger<NovelSensitiveWordChecker> logger)
    {
        _logger = logger;
        _configPath = ResolveConfigPath(hostEnvironment.ContentRootPath);
    }

    public IReadOnlyList<SensitiveWordHitItem> Scan(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return Array.Empty<SensitiveWordHitItem>();

        EnsureLoaded();
        var hits = new List<SensitiveWordHitItem>();
        var occupied = new List<(int Start, int End)>();
        var normalized = NormalizeForScan(text);

        foreach (var entry in _entries!)
        {
            ScanEntry(text, normalized, entry, hits, occupied);
        }

        return hits
            .OrderBy(h => h.Position)
            .ThenBy(h => h.Word, StringComparer.Ordinal)
            .ToList();
    }

    public SensitiveWordCatalogInfo GetCatalogInfo()
    {
        EnsureLoaded();
        return _catalogInfo!;
    }

    public IReadOnlyDictionary<string, string> GetWordPresets()
    {
        EnsureLoaded();
        return _wordPresets!;
    }

    public string? GetCategoryDefaultReplacement(string categoryId)
    {
        EnsureLoaded();
        return _categoryReplacements!.TryGetValue(categoryId, out var value) ? value : null;
    }

    public string? ResolveCanonicalWord(string matchedWord)
    {
        EnsureLoaded();
        if (_aliasToCanonical!.TryGetValue(matchedWord, out var canonical))
            return canonical;
        return matchedWord;
    }

    private static void ScanEntry(
        string text,
        string normalized,
        SensitiveWordEntry entry,
        List<SensitiveWordHitItem> hits,
        List<(int Start, int End)> occupied)
    {
        var index = 0;
        while (index < text.Length)
        {
            if (!TryFindPatternIndex(text, normalized, entry.MatchedWord, index, out var found, out var matchLength))
                break;

            var end = found + matchLength;
            if (!IsOccupied(occupied, found, end))
            {
                hits.Add(new SensitiveWordHitItem(
                    Guid.NewGuid(),
                    text.Substring(found, matchLength),
                    entry.CanonicalWord,
                    entry.CategoryId,
                    entry.CategoryName,
                    entry.Severity,
                    null,
                    null,
                    ExtractSnippet(text, found, matchLength),
                    found));
                occupied.Add((found, end));
            }

            index = found + Math.Max(1, matchLength);
        }
    }

    private static bool TryFindPatternIndex(
        string text,
        string normalized,
        string pattern,
        int startIndex,
        out int found,
        out int matchLength)
    {
        found = -1;
        matchLength = pattern.Length;

        var direct = text.IndexOf(pattern, startIndex, StringComparison.Ordinal);
        if (direct >= 0)
        {
            found = direct;
            return true;
        }

        if (!string.Equals(text, normalized, StringComparison.Ordinal))
        {
            var normalizedPattern = NormalizeForScan(pattern);
            var normalizedIndex = normalized.IndexOf(normalizedPattern, startIndex, StringComparison.Ordinal);
            if (normalizedIndex >= 0)
            {
                var mapped = MapNormalizedIndexToOriginal(text, normalized, normalizedIndex);
                if (mapped >= startIndex && mapped + pattern.Length <= text.Length)
                {
                    var slice = text.Substring(mapped, pattern.Length);
                    if (string.Equals(NormalizeForScan(slice), normalizedPattern, StringComparison.Ordinal))
                    {
                        found = mapped;
                        return true;
                    }
                }
            }
        }

        var compactPattern = CompactCjk(pattern);
        if (compactPattern.Length >= 2)
        {
            var compact = BuildCompactMap(text);
            var searchFrom = 0;
            if (startIndex > 0)
            {
                var compactStart = compact.IndexMap.FindIndex(i => i >= startIndex);
                if (compactStart >= 0) searchFrom = compactStart;
            }

            var compactIndex = compact.Text.IndexOf(compactPattern, searchFrom, StringComparison.Ordinal);
            if (compactIndex >= 0)
            {
                var mapped = MapCompactIndexToOriginal(compact, compactIndex, compactPattern.Length);
                if (mapped >= startIndex)
                {
                    found = mapped;
                    matchLength = compact.IndexMap[Math.Min(compactIndex + compactPattern.Length - 1, compact.IndexMap.Count - 1)] - mapped + 1;
                    return true;
                }
            }
        }

        return false;
    }

    private static string NormalizeForScan(string text)
        => text.Normalize(NormalizationForm.FormKC);

    private static string CompactCjk(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch) || ch is '\u200b' or '\u200c' or '\u200d' or '\ufeff')
                continue;
            sb.Append(ch);
        }
        return sb.ToString();
    }

    private sealed record CompactTextResult(string Text, List<int> IndexMap);

    private static CompactTextResult BuildCompactMap(string text)
    {
        var sb = new StringBuilder(text.Length);
        var map = new List<int>(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (char.IsWhiteSpace(ch) || ch is '\u200b' or '\u200c' or '\u200d' or '\ufeff')
                continue;
            map.Add(i);
            sb.Append(ch);
        }
        return new CompactTextResult(sb.ToString(), map);
    }

    private static int MapCompactIndexToOriginal(CompactTextResult compact, int compactIndex, int length)
    {
        if (compactIndex < 0 || compactIndex >= compact.IndexMap.Count)
            return -1;
        return compact.IndexMap[compactIndex];
    }

    private static int MapNormalizedIndexToOriginal(string original, string normalized, int normalizedIndex)
    {
        if (normalizedIndex < 0 || normalizedIndex >= normalized.Length)
            return -1;
        if (string.Equals(original, normalized, StringComparison.Ordinal))
            return normalizedIndex;

        var o = 0;
        var n = 0;
        while (o < original.Length && n < normalized.Length)
        {
            if (n == normalizedIndex) return o;
            var oChar = char.ConvertToUtf32(original, o);
            var nChar = char.ConvertToUtf32(normalized, n);
            if (oChar == nChar)
            {
                o += char.IsSurrogate(original[o]) ? 2 : 1;
                n += char.IsSurrogate(normalized[n]) ? 2 : 1;
                continue;
            }

            var oStr = original[o].ToString().Normalize(NormalizationForm.FormKC);
            var nStr = normalized[n].ToString().Normalize(NormalizationForm.FormKC);
            if (string.Equals(oStr, nStr, StringComparison.Ordinal))
            {
                o++;
                n++;
                continue;
            }

            o++;
        }

        return n == normalizedIndex && o <= original.Length ? Math.Min(o, original.Length - 1) : -1;
    }

    private static bool IsOccupied(List<(int Start, int End)> occupied, int start, int end)
        => occupied.Any(range => start < range.End && end > range.Start);

    private void EnsureLoaded()
    {
        if (_entries is not null && IsConfigFresh())
            return;

        lock (_sync)
        {
            if (_entries is not null && IsConfigFresh())
                return;

            ReloadLocked();
        }
    }

    private bool IsConfigFresh()
        => File.Exists(_configPath)
           && File.GetLastWriteTimeUtc(_configPath) <= _configLoadedAt
           && _entries is not null;

    private void ReloadLocked()
    {
        SensitiveWordConfigFile? config = null;
        if (File.Exists(_configPath))
        {
            try
            {
                var json = File.ReadAllText(_configPath);
                config = JsonSerializer.Deserialize<SensitiveWordConfigFile>(json, JsonOptions);
                _configLoadedAt = File.GetLastWriteTimeUtc(_configPath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load sensitive words config from {Path}", _configPath);
            }
        }

        var categories = config?.Categories ?? [];
        var entries = new List<SensitiveWordEntry>();
        var categorySummaries = new List<SensitiveWordCategorySummary>();
        var aliasToCanonical = new Dictionary<string, string>(StringComparer.Ordinal);
        _wordPresets = BuildPresetMap(config?.WordReplacements);
        _categoryReplacements = BuildPresetMap(config?.CategoryReplacements);
        var aliasMap = BuildAliasMap(config?.WordAliases);

        void AddWord(
            string matched,
            string canonical,
            string categoryId,
            string categoryName,
            string severity)
        {
            if (string.IsNullOrWhiteSpace(matched)) return;
            matched = matched.Trim();
            canonical = string.IsNullOrWhiteSpace(canonical) ? matched : canonical.Trim();
            aliasToCanonical[matched] = canonical;

            entries.Add(new SensitiveWordEntry(
                matched,
                canonical,
                categoryId,
                categoryName,
                severity));
        }

        foreach (var category in categories)
        {
            if (string.IsNullOrWhiteSpace(category.Id) || string.IsNullOrWhiteSpace(category.Name))
                continue;

            var words = (category.Words ?? [])
                .Select(w => w?.Trim())
                .Where(w => !string.IsNullOrWhiteSpace(w))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (words.Count == 0) continue;

            categorySummaries.Add(new SensitiveWordCategorySummary(
                category.Id.Trim(),
                category.Name.Trim(),
                NormalizeSeverity(category.Severity),
                words.Count));

            foreach (var word in words)
            {
                AddWord(word!, word!, category.Id.Trim(), category.Name.Trim(), NormalizeSeverity(category.Severity));
                if (aliasMap.TryGetValue(word!, out var aliases))
                {
                    foreach (var alias in aliases)
                        AddWord(alias, word!, category.Id.Trim(), category.Name.Trim(), NormalizeSeverity(category.Severity));
                }
            }
        }

        foreach (var preset in _wordPresets.Keys)
        {
            if (aliasToCanonical.ContainsKey(preset)) continue;
            AddWord(preset, preset, "preset", "词库预设", "high");
        }

        if (_wordPresets.Count == 0) _wordPresets = new Dictionary<string, string>();
        if (_categoryReplacements.Count == 0) _categoryReplacements = new Dictionary<string, string>();

        _entries = entries
            .OrderByDescending(e => e.MatchedWord.Length)
            .ToList();
        _aliasToCanonical = aliasToCanonical;
        _catalogInfo = new SensitiveWordCatalogInfo(
            _configPath,
            categorySummaries,
            aliasToCanonical.Count);
    }

    private static string NormalizeSeverity(string? severity)
        => severity?.Trim().ToLowerInvariant() switch
        {
            "high" => "high",
            "medium" => "medium",
            "low" => "low",
            _ => "medium"
        };

    private static string ExtractSnippet(string text, int index, int length)
    {
        var start = Math.Max(0, index - SnippetRadius);
        var end = Math.Min(text.Length, index + length + SnippetRadius);
        return text[start..end].Replace('\r', ' ').Replace('\n', ' ').Trim();
    }

    private static string ResolveConfigPath(string contentRootPath)
    {
        var candidates = new[]
        {
            Path.Combine(contentRootPath, "config", "sensitive-words.json"),
            Path.Combine(AppContext.BaseDirectory, "config", "sensitive-words.json")
        };

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
                return candidate;
        }

        return candidates[0];
    }

    private static IReadOnlyDictionary<string, string> BuildPresetMap(Dictionary<string, string>? source)
    {
        if (source is null || source.Count == 0)
            return new Dictionary<string, string>();

        return source
            .Where(kv => !string.IsNullOrWhiteSpace(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
            .ToDictionary(kv => kv.Key.Trim(), kv => kv.Value.Trim(), StringComparer.Ordinal);
    }

    private static Dictionary<string, List<string>> BuildAliasMap(Dictionary<string, List<string>>? source)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        if (source is null) return result;

        foreach (var (canonical, aliases) in source)
        {
            if (string.IsNullOrWhiteSpace(canonical) || aliases is null) continue;
            var cleaned = aliases
                .Select(a => a?.Trim())
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (cleaned.Count > 0)
                result[canonical.Trim()] = cleaned!;
        }

        return result;
    }

    private sealed record SensitiveWordEntry(
        string MatchedWord,
        string CanonicalWord,
        string CategoryId,
        string CategoryName,
        string Severity);

    private sealed class SensitiveWordConfigFile
    {
        public Dictionary<string, string>? WordReplacements { get; set; }
        public Dictionary<string, string>? CategoryReplacements { get; set; }
        public Dictionary<string, List<string>>? WordAliases { get; set; }
        public List<SensitiveWordCategoryFile>? Categories { get; set; }
    }

    private sealed class SensitiveWordCategoryFile
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Severity { get; set; }
        public List<string>? Words { get; set; }
    }
}
