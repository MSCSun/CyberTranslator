namespace CyberTranslator.Business.Knowledge.Services;

public static class KnowledgeChunker
{
    public static IReadOnlyList<(int Index, string Content, string? Anchor)> Chunk(
        string text,
        int chunkSize,
        int overlap,
        IReadOnlyList<(string Anchor, string Section)>? sections = null)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

        if (sections is { Count: > 0 })
        {
            var fromSections = new List<(int, string, string?)>();
            var idx = 0;
            foreach (var (anchor, section) in sections)
            {
                foreach (var piece in SplitWindow(section, chunkSize, overlap))
                    fromSections.Add((idx++, piece, anchor));
            }

            if (fromSections.Count > 0)
                return fromSections;
        }

        return SplitWindow(text, chunkSize, overlap)
            .Select((c, i) => (i, c, (string?)null))
            .ToList();
    }

    private static IEnumerable<string> SplitWindow(string text, int chunkSize, int overlap)
    {
        text = text.Replace("\r\n", "\n").Trim();
        if (text.Length == 0) yield break;
        if (text.Length <= chunkSize)
        {
            yield return text;
            yield break;
        }

        overlap = Math.Clamp(overlap, 0, chunkSize / 2);
        var start = 0;
        while (start < text.Length)
        {
            var end = Math.Min(start + chunkSize, text.Length);
            if (end < text.Length)
            {
                var lookBack = Math.Min(120, end - start);
                var soft = text.LastIndexOfAny(['\n', '。', '！', '？', '.', '!', '?'], end - 1, lookBack);
                if (soft > start + chunkSize / 3)
                    end = soft + 1;
            }

            var piece = text[start..end].Trim();
            if (!string.IsNullOrWhiteSpace(piece))
                yield return piece;

            if (end >= text.Length) yield break;
            var next = end - overlap;
            start = next <= start ? end : next;
        }
    }
}
