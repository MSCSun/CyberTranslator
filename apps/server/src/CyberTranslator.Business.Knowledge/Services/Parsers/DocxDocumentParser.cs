using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using DrawingText = DocumentFormat.OpenXml.Drawing.Text;
using CyberTranslator.Business.Knowledge.Abstractions;
using CyberTranslator.Business.Knowledge.Models;

namespace CyberTranslator.Business.Knowledge.Services.Parsers;

public sealed class DocxDocumentParser : IDocumentParser
{
    public bool CanParse(string fileName, string? mimeType)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext == ".docx"
               || string.Equals(mimeType,
                   "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                   StringComparison.OrdinalIgnoreCase);
    }

    public Task<ParsedDocument> ParseAsync(Stream stream, string fileName, CancellationToken ct)
    {
        using var ms = OpenXmlHelpers.Buffer(stream);
        try
        {
            using var doc = WordprocessingDocument.Open(ms, false);
            var sb = new StringBuilder();
            var main = doc.MainDocumentPart
                       ?? throw new InvalidOperationException("DOCX 无法打开主文档部件。");

            void AppendElement(DocumentFormat.OpenXml.OpenXmlElement? root, string? label = null)
            {
                if (root is null) return;
                var chunk = OpenXmlHelpers.CollectWordText(root);
                if (string.IsNullOrWhiteSpace(chunk)) return;
                if (!string.IsNullOrWhiteSpace(label))
                    sb.AppendLine($"[{label}]");
                sb.AppendLine(chunk);
                sb.AppendLine();
            }

            AppendElement(main.Document?.Body);
            foreach (var h in main.HeaderParts)
                AppendElement(h.Header, "页眉");
            foreach (var f in main.FooterParts)
                AppendElement(f.Footer, "页脚");
            if (main.FootnotesPart?.Footnotes is not null)
                AppendElement(main.FootnotesPart.Footnotes, "脚注");
            if (main.EndnotesPart?.Endnotes is not null)
                AppendElement(main.EndnotesPart.Endnotes, "尾注");

            if (main.Document?.Body is not null)
            {
                foreach (var t in main.Document.Body.Descendants<DrawingText>())
                {
                    var v = t.Text?.Trim();
                    if (!string.IsNullOrWhiteSpace(v))
                        sb.AppendLine(v);
                }
            }

            var text = OpenXmlHelpers.Normalize(sb.ToString());
            if (string.IsNullOrWhiteSpace(text) || text.Length < 2)
                text = OpenXmlHelpers.Normalize(main.Document?.Body?.InnerText ?? "");

            if (string.IsNullOrWhiteSpace(text) || text.Length < 2)
            {
                throw new InvalidOperationException(
                    "DOCX 未提取到文本内容（可能是纯扫描图/空文档）。请另存为含可复制文字的 DOCX，或导出为 PDF/TXT 后再上传。");
            }

            var title = Path.GetFileNameWithoutExtension(fileName);
            var core = doc.PackageProperties.Title;
            if (!string.IsNullOrWhiteSpace(core))
                title = core.Trim();

            return Task.FromResult(new ParsedDocument(title, text, null));
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"DOCX 解析失败：{ex.Message}", ex);
        }
    }
}

/// <summary>XLSX 工作簿单元格文本。</summary>
