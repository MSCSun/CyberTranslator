using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services.ShortStoryBatch;

internal static class ShortStoryBatchCsvParser
{
    public static IReadOnlyList<ShortStoryBatchTopicInput> Parse(string csvText)
    {
        var items = new List<ShortStoryBatchTopicInput>();
        using var reader = new StringReader(csvText);
        var firstLine = reader.ReadLine();
        if (string.IsNullOrWhiteSpace(firstLine))
            return items;

        var hasHeader = firstLine.Contains("title", StringComparison.OrdinalIgnoreCase);
        if (!hasHeader)
            items.Add(ParseRecord(firstLine));

        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            items.Add(ParseRecord(line));
        }

        return items;
    }

    public static ShortStoryBatchTopicInput ParseRecord(string line)
    {
        var parts = SplitCsvLine(line);
        return new ShortStoryBatchTopicInput(
            parts.ElementAtOrDefault(0) is { Length: > 0 } title ? title : "未命名",
            parts.ElementAtOrDefault(1) ?? string.Empty,
            NullIfEmpty(parts.ElementAtOrDefault(2)),
            NullIfEmpty(parts.ElementAtOrDefault(3)));
    }

    public static string Serialize(IReadOnlyList<ShortStoryBatchTopicInput> items)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("title,overview,genre,tags");
        foreach (var item in items)
        {
            sb.Append(EscapeField(item.Title)).Append(',')
                .Append(EscapeField(item.Overview)).Append(',')
                .Append(EscapeField(item.Genre ?? string.Empty)).Append(',')
                .AppendLine(EscapeField(item.Tags ?? string.Empty));
        }
        return sb.ToString();
    }

    internal static List<string> SplitCsvLine(string line)
    {
        var fields = new List<string>();
        var current = new System.Text.StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(ch);
                }
            }
            else if (ch == '"')
            {
                inQuotes = true;
            }
            else if (ch == ',')
            {
                fields.Add(current.ToString().Trim());
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }

        fields.Add(current.ToString().Trim());
        return fields;
    }

    private static string EscapeField(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }

    private static string? NullIfEmpty(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
