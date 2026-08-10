using CyberTranslator.Core.Llm;
using System.Text;
using System.Text.Json;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;

namespace CyberTranslator.Api.Services.Music;

public interface IMusicLrcAlignService
{
    Task<IReadOnlyList<double>?> AlignWithLlmAsync(
        Guid userId,
        IReadOnlyList<string> singableLines,
        double durationSeconds,
        double windowStart,
        double windowEnd,
        CancellationToken ct);
}

public sealed class MusicLrcAlignService : IMusicLrcAlignService
{
    private readonly ModelRouter _router;
    private readonly ILogger<MusicLrcAlignService> _logger;

    public MusicLrcAlignService(ModelRouter router, ILogger<MusicLrcAlignService> logger)
    {
        _router = router;
        _logger = logger;
    }

    public async Task<IReadOnlyList<double>?> AlignWithLlmAsync(
        Guid userId,
        IReadOnlyList<string> singableLines,
        double durationSeconds,
        double windowStart,
        double windowEnd,
        CancellationToken ct)
    {
        if (singableLines.Count == 0) return null;

        var prompt = BuildPrompt(singableLines, durationSeconds, windowStart, windowEnd);
        try
        {
            var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.Music, ct);
            var raw = await resolved.Client.SendAsync(prompt, true, ct, resolved.ModelName);
            return ParseTimestamps(raw, singableLines.Count, windowStart, windowEnd, durationSeconds);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "LLM LRC alignment failed");
            return null;
        }
    }

    private static string BuildPrompt(
        IReadOnlyList<string> singableLines,
        double durationSeconds,
        double windowStart,
        double windowEnd)
    {
        var sb = new StringBuilder();
        sb.AppendLine("你是专业音乐时间轴编辑。根据歌曲总时长与人声窗口，为每句歌词分配开始时间（秒）。");
        sb.AppendLine("注意：前奏通常占窗口开始前的静音；每行字数越多演唱越久；副歌重复时时间应递增。");
        sb.AppendLine($"总时长：{durationSeconds:F1} 秒");
        sb.AppendLine($"人声窗口：{windowStart:F1} - {windowEnd:F1} 秒");
        sb.AppendLine();
        sb.AppendLine("歌词行（index 从 0 开始）：");
        for (var i = 0; i < singableLines.Count; i++)
        {
            sb.AppendLine($"{i}: {singableLines[i]}");
        }

        sb.AppendLine();
        sb.AppendLine("只输出 JSON 数组，不要 markdown，格式：");
        sb.AppendLine("[{\"index\":0,\"start\":8.5},{\"index\":1,\"start\":12.3}]");
        sb.AppendLine("必须为每一行提供 start，且 start 严格递增，最后一行 start 应小于总时长。");
        return sb.ToString();
    }

    internal static IReadOnlyList<double>? ParseTimestamps(
        string raw,
        int expectedCount,
        double windowStart,
        double windowEnd,
        double durationSeconds)
    {
        var json = ExtractJson(raw);
        if (string.IsNullOrWhiteSpace(json)) return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;

            var map = new Dictionary<int, double>();
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (!item.TryGetProperty("index", out var indexEl)) continue;
                if (!item.TryGetProperty("start", out var startEl)) continue;
                if (!indexEl.TryGetInt32(out var index)) continue;
                if (!TryReadDouble(startEl, out var start)) continue;
                map[index] = start;
            }

            if (map.Count == 0) return null;

            var times = new double[expectedCount];
            for (var i = 0; i < expectedCount; i++)
            {
                if (map.TryGetValue(i, out var start))
                {
                    times[i] = start;
                }
                else if (i > 0)
                {
                    times[i] = times[i - 1] + 2.5;
                }
                else
                {
                    times[i] = windowStart;
                }
            }

            for (var i = 1; i < times.Length; i++)
            {
                if (times[i] <= times[i - 1]) times[i] = times[i - 1] + 0.35;
            }

            if (times[0] < windowStart) times[0] = windowStart;
            if (times[^1] > durationSeconds - 0.2)
            {
                times = LrcTextHelper.NormalizeTimestampSpan(
                    times, durationSeconds, windowStart, windowEnd).ToArray();
            }

            return times;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool TryReadDouble(JsonElement el, out double value)
    {
        if (el.ValueKind == JsonValueKind.Number)
        {
            value = el.GetDouble();
            return true;
        }

        if (el.ValueKind == JsonValueKind.String && double.TryParse(el.GetString(), out value))
        {
            return true;
        }

        value = 0;
        return false;
    }

    private static string? ExtractJson(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var start = text.IndexOf('[');
        var end = text.LastIndexOf(']');
        if (start < 0 || end <= start) return null;
        return text[start..(end + 1)];
    }
}
