using HtmlAgilityPack;

namespace CyberTranslator.Business.Knowledge.Services.Parsers;

public sealed class HtmlDocumentParser : IDocumentParser
{
    public bool CanParse(string fileName, string? mimeType)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext is ".html" or ".htm"
               || (mimeType is not null && mimeType.Contains("html", StringComparison.OrdinalIgnoreCase));
    }

    public Task<ParsedDocument> ParseAsync(Stream stream, string fileName, CancellationToken ct)
    {
        using var reader = new StreamReader(stream);
        var html = reader.ReadToEnd();
        return Task.FromResult(ParseHtml(html, Path.GetFileNameWithoutExtension(fileName)));
    }

    public static ParsedDocument ParseHtml(string html, string fallbackTitle)
    {
        var doc = new HtmlDocument();
        doc.LoadHtml(html);

        var title = doc.DocumentNode.SelectSingleNode("//title")?.InnerText?.Trim();
        if (string.IsNullOrWhiteSpace(title))
            title = fallbackTitle;

        foreach (var node in doc.DocumentNode.SelectNodes("//script|//style|//noscript|//svg|//nav|//footer")
                     ?? Enumerable.Empty<HtmlNode>())
        {
            node.Remove();
        }

        var main = doc.DocumentNode.SelectSingleNode("//article")
                   ?? doc.DocumentNode.SelectSingleNode("//main")
                   ?? doc.DocumentNode.SelectSingleNode("//body")
                   ?? doc.DocumentNode;

        var text = HtmlEntity.DeEntitize(main.InnerText ?? "");
        text = System.Text.RegularExpressions.Regex.Replace(text, @"[ \t]+\n", "\n");
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\n{3,}", "\n\n");
        text = System.Text.RegularExpressions.Regex.Replace(text, @"[ \t]{2,}", " ");
        text = text.Trim();

        if (string.IsNullOrWhiteSpace(text) || text.Length < 40)
            throw new InvalidOperationException("HTML 未能提取到足够正文。");

        return new ParsedDocument(title!, text, null);
    }
}
