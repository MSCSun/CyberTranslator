using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Abstractions;
using DocumentFormat.OpenXml.Packaging;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using CyberTranslator.Business.Knowledge.Options;

namespace CyberTranslator.Business.Knowledge.Services;

/// <summary>从 PDF/DOCX/PPTX 抽取内嵌图到 workDir/assets。</summary>
public sealed class DocumentImageExtractor : IDocumentImageExtractor
{
    private readonly ILogger<DocumentImageExtractor> _logger;

    public DocumentImageExtractor(ILogger<DocumentImageExtractor> logger)
    {
        _logger = logger;
    }

    public async Task<IReadOnlyList<ExtractedDocImage>> ExtractAsync(
        string storagePath,
        string fileName,
        string workDir,
        KnowledgeImageCaptionOptions options,
        CancellationToken ct)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        var assetsDir = Path.Combine(workDir, "assets");
        Directory.CreateDirectory(assetsDir);

        try
        {
            return ext switch
            {
                ".pdf" => await Task.Run(() => ExtractPdf(storagePath, assetsDir, options, ct), ct),
                ".docx" => await Task.Run(() => ExtractDocx(storagePath, assetsDir, options, ct), ct),
                ".pptx" => await Task.Run(() => ExtractPptx(storagePath, assetsDir, options, ct), ct),
                _ => Array.Empty<ExtractedDocImage>()
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to extract images from {File}", fileName);
            return Array.Empty<ExtractedDocImage>();
        }
    }

    private List<ExtractedDocImage> ExtractPdf(
        string storagePath,
        string assetsDir,
        KnowledgeImageCaptionOptions options,
        CancellationToken ct)
    {
        var results = new List<ExtractedDocImage>();
        using var document = PdfDocument.Open(storagePath);
        var globalIndex = 0;

        foreach (Page page in document.GetPages())
        {
            ct.ThrowIfCancellationRequested();
            if (results.Count >= options.MaxImagesPerDocument) break;

            var pageText = page.Text?.Trim();
            var nearby = Truncate(pageText, 240);
            var imgIndex = 0;

            foreach (var image in page.GetImages())
            {
                ct.ThrowIfCancellationRequested();
                if (results.Count >= options.MaxImagesPerDocument) break;

                if (!TryDecodePdfImage(image, out var bytes, out var ext))
                    continue;
                if (bytes.Length < options.MinImageBytes)
                    continue;

                globalIndex++;
                imgIndex++;
                var rel = $"assets/p{page.Number}_img{imgIndex}{ext}";
                var abs = Path.Combine(assetsDir, Path.GetFileName(rel));
                File.WriteAllBytes(abs, bytes);
                results.Add(new ExtractedDocImage(rel, page.Number, null, nearby));
            }
        }

        _logger.LogInformation("Extracted {Count} images from PDF {Path}", results.Count, storagePath);
        return results;
    }

    private static bool TryDecodePdfImage(IPdfImage image, out byte[] bytes, out string ext)
    {
        bytes = Array.Empty<byte>();
        ext = ".bin";
        try
        {
            if (image.TryGetPng(out var png) && png is { Length: > 0 })
            {
                bytes = png;
                ext = ".png";
                return true;
            }
        }
        catch
        {
            /* fall through */
        }

        try
        {
            var raw = image.RawBytes.ToArray();
            if (raw.Length == 0) return false;

            // 常见嵌入 JPEG
            if (raw.Length > 3 && raw[0] == 0xFF && raw[1] == 0xD8)
            {
                bytes = raw;
                ext = ".jpg";
                return true;
            }

            // PNG 签名
            if (raw.Length > 8 && raw[0] == 0x89 && raw[1] == 0x50)
            {
                bytes = raw;
                ext = ".png";
                return true;
            }

            bytes = raw;
            ext = ".bin";
            return raw.Length >= 3072;
        }
        catch
        {
            return false;
        }
    }

    private List<ExtractedDocImage> ExtractDocx(
        string storagePath,
        string assetsDir,
        KnowledgeImageCaptionOptions options,
        CancellationToken ct)
    {
        var results = new List<ExtractedDocImage>();
        using var doc = WordprocessingDocument.Open(storagePath, false);
        var main = doc.MainDocumentPart;
        if (main is null) return results;

        var bodyText = Truncate(main.Document?.Body?.InnerText, 240);
        var index = 0;
        foreach (var part in main.ImageParts)
        {
            ct.ThrowIfCancellationRequested();
            if (results.Count >= options.MaxImagesPerDocument) break;

            using var stream = part.GetStream();
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            var bytes = ms.ToArray();
            if (bytes.Length < options.MinImageBytes) continue;

            index++;
            var ext = ExtFromContentType(part.ContentType);
            var rel = $"assets/docx_img{index}{ext}";
            File.WriteAllBytes(Path.Combine(assetsDir, Path.GetFileName(rel)), bytes);
            results.Add(new ExtractedDocImage(rel, null, null, bodyText));
        }

        _logger.LogInformation("Extracted {Count} images from DOCX {Path}", results.Count, storagePath);
        return results;
    }

    private List<ExtractedDocImage> ExtractPptx(
        string storagePath,
        string assetsDir,
        KnowledgeImageCaptionOptions options,
        CancellationToken ct)
    {
        var results = new List<ExtractedDocImage>();
        using var pres = PresentationDocument.Open(storagePath, false);
        var presentationPart = pres.PresentationPart;
        if (presentationPart?.Presentation?.SlideIdList is null) return results;

        var slideIndex = 0;
        foreach (var slideId in presentationPart.Presentation.SlideIdList.Elements<DocumentFormat.OpenXml.Presentation.SlideId>())
        {
            ct.ThrowIfCancellationRequested();
            if (results.Count >= options.MaxImagesPerDocument) break;
            slideIndex++;
            if (slideId.RelationshipId?.Value is null) continue;
            if (presentationPart.GetPartById(slideId.RelationshipId.Value) is not SlidePart slide)
                continue;

            var slideText = Truncate(
                string.Join(" ", slide.Slide.Descendants<DocumentFormat.OpenXml.Drawing.Text>()
                    .Select(t => t.Text?.Trim())
                    .Where(t => !string.IsNullOrWhiteSpace(t))),
                240);

            var imgIndex = 0;
            foreach (var part in slide.ImageParts)
            {
                ct.ThrowIfCancellationRequested();
                if (results.Count >= options.MaxImagesPerDocument) break;

                using var stream = part.GetStream();
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                var bytes = ms.ToArray();
                if (bytes.Length < options.MinImageBytes) continue;

                imgIndex++;
                var ext = ExtFromContentType(part.ContentType);
                var rel = $"assets/s{slideIndex}_img{imgIndex}{ext}";
                File.WriteAllBytes(Path.Combine(assetsDir, Path.GetFileName(rel)), bytes);
                results.Add(new ExtractedDocImage(rel, null, slideIndex, slideText));
            }
        }

        _logger.LogInformation("Extracted {Count} images from PPTX {Path}", results.Count, storagePath);
        return results;
    }

    private static string ExtFromContentType(string? contentType) =>
        (contentType ?? "").ToLowerInvariant() switch
        {
            "image/png" => ".png",
            "image/jpeg" or "image/jpg" => ".jpg",
            "image/webp" => ".webp",
            "image/gif" => ".gif",
            "image/bmp" => ".bmp",
            _ => ".bin"
        };

    private static string? Truncate(string? text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Trim();
        return text.Length <= max ? text : text[..max] + "…";
    }
}
