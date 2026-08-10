using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace CyberTranslator.Business.Knowledge.Services.Parsers;

public sealed class PdfDocumentParser : IDocumentParser
{
    public bool CanParse(string fileName, string? mimeType)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext == ".pdf"
               || string.Equals(mimeType, "application/pdf", StringComparison.OrdinalIgnoreCase);
    }

    public Task<ParsedDocument> ParseAsync(Stream stream, string fileName, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        ms.Position = 0;

        using var document = PdfDocument.Open(ms);
        var sb = new System.Text.StringBuilder();
        var sections = new List<(string Anchor, string Section)>();
        var pageIndex = 0;
        foreach (Page page in document.GetPages())
        {
            ct.ThrowIfCancellationRequested();
            pageIndex++;
            var pageText = page.Text?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(pageText))
                continue;
            sb.AppendLine(pageText);
            sb.AppendLine();
            sections.Add(($"p{pageIndex}", pageText));
        }

        var text = sb.ToString().Trim();
        if (string.IsNullOrWhiteSpace(text) || text.Length < 20)
        {
            throw new InvalidOperationException(
                "PDF 未能提取到有效文本（可能是扫描件/纯图片）。MVP 不支持 OCR，请上传可复制文本的 PDF、TXT 或 MD。");
        }

        var title = document.Information?.Title;
        if (string.IsNullOrWhiteSpace(title))
            title = Path.GetFileNameWithoutExtension(fileName);

        return Task.FromResult(new ParsedDocument(title!, text, null, sections));
    }
}
