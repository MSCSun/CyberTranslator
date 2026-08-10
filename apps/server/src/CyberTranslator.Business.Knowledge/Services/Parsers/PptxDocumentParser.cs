using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DrawingText = DocumentFormat.OpenXml.Drawing.Text;
using CyberTranslator.Business.Knowledge.Abstractions;
using CyberTranslator.Business.Knowledge.Models;

namespace CyberTranslator.Business.Knowledge.Services.Parsers;

public sealed class PptxDocumentParser : IDocumentParser
{
    public bool CanParse(string fileName, string? mimeType)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext is ".pptx" or ".pptm"
               || string.Equals(mimeType,
                   "application/vnd.openxmlformats-officedocument.presentationml.presentation",
                   StringComparison.OrdinalIgnoreCase);
    }

    public Task<ParsedDocument> ParseAsync(Stream stream, string fileName, CancellationToken ct)
    {
        using var ms = OpenXmlHelpers.Buffer(stream);
        try
        {
            using var doc = PresentationDocument.Open(ms, false);
            var pres = doc.PresentationPart ?? throw new InvalidOperationException("PPT 为空。");
            var sb = new StringBuilder();
            var index = 0;

            var slideIds = pres.Presentation?.SlideIdList
                ?.Elements<DocumentFormat.OpenXml.Presentation.SlideId>() ?? [];
            foreach (var slideId in slideIds)
            {
                ct.ThrowIfCancellationRequested();
                index++;
                if (slideId.RelationshipId?.Value is null) continue;
                if (pres.GetPartById(slideId.RelationshipId.Value) is not SlidePart slide) continue;

                var texts = slide.Slide.Descendants<DrawingText>()
                    .Select(t => t.Text?.Trim())
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .Cast<string>()
                    .ToList();

                if (texts.Count == 0) continue;
                sb.AppendLine($"## 幻灯片 {index}");
                foreach (var t in texts)
                    sb.AppendLine(t);
                sb.AppendLine();
            }

            var text = OpenXmlHelpers.Normalize(sb.ToString());
            if (string.IsNullOrWhiteSpace(text))
                throw new InvalidOperationException("PPT 未提取到文本（可能是纯图片幻灯片）。");

            return Task.FromResult(new ParsedDocument(
                Path.GetFileNameWithoutExtension(fileName),
                text,
                null));
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"PPT 解析失败：{ex.Message}", ex);
        }
    }
}
