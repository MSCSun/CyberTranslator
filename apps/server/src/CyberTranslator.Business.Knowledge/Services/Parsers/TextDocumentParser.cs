using System.Text;

namespace CyberTranslator.Business.Knowledge.Services.Parsers;

public sealed class TextDocumentParser : IDocumentParser
{
    private static readonly string[] Exts = [".txt", ".md", ".markdown", ".csv", ".log"];

    public bool CanParse(string fileName, string? mimeType)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (Exts.Contains(ext)) return true;
        if (mimeType is null) return false;
        return mimeType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
               || mimeType.Contains("markdown", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<ParsedDocument> ParseAsync(Stream stream, string fileName, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms, ct);
        var bytes = ms.ToArray();
        var text = DecodeText(bytes);
        var title = Path.GetFileNameWithoutExtension(fileName);
        if (fileName.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
            || fileName.EndsWith(".markdown", StringComparison.OrdinalIgnoreCase))
        {
            var firstLine = text.Split('\n', 2)[0].Trim();
            if (firstLine.StartsWith('#'))
                title = firstLine.TrimStart('#').Trim();
        }

        return new ParsedDocument(title, text.Trim(), DetectLang(text));
    }

    internal static string DecodeText(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);

        var utf8 = Encoding.UTF8.GetString(bytes);
        if (!utf8.Contains('\uFFFD'))
            return utf8;

        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(936).GetString(bytes);
        }
        catch
        {
            return utf8;
        }
    }

    private static string DetectLang(string text)
    {
        var sample = text.Length > 500 ? text[..500] : text;
        var cjk = sample.Count(c => c is >= '\u4e00' and <= '\u9fff');
        return cjk > sample.Length * 0.1 ? "zh" : "en";
    }
}
