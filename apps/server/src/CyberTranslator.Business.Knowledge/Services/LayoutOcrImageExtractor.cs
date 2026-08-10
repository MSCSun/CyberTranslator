using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace CyberTranslator.Business.Knowledge.Services;

/// <summary>从图片文件或 PDF 内嵌图抽取 OCR 用字节（PNG/JPEG）。</summary>
public static class LayoutOcrImageExtractor
{
    public static bool IsImageExt(string ext) =>
        ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp" or ".gif" or ".tif" or ".tiff";

    /// <summary>返回 (页码, 图片字节)。单图文件页码为 1。</summary>
    public static List<(int Page, byte[] Bytes)> Extract(
        string filePath,
        string fileName,
        int maxImages,
        ILogger? logger = null)
    {
        var list = new List<(int, byte[])>();
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        try
        {
            if (IsImageExt(ext))
            {
                list.Add((1, File.ReadAllBytes(filePath)));
                return list;
            }

            if (ext != ".pdf")
                return list;

            using var document = PdfDocument.Open(filePath);
            foreach (Page page in document.GetPages())
            {
                foreach (var image in page.GetImages())
                {
                    if (!TryDecodePdfImage(image, out var bytes)) continue;
                    list.Add((page.Number, bytes));
                    if (list.Count >= maxImages) return list;
                }
            }
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Failed extracting images for OCR from {Path}", filePath);
        }

        return list;
    }

    public static bool TryDecodePdfImage(IPdfImage image, out byte[] bytes)
    {
        bytes = Array.Empty<byte>();
        try
        {
            if (image.TryGetPng(out var png) && png is { Length: > 0 })
            {
                bytes = png;
                return true;
            }
        }
        catch
        {
            /* ignore */
        }

        try
        {
            var raw = image.RawBytes.ToArray();
            if (raw.Length == 0) return false;
            if (raw.Length > 3 && raw[0] == 0xFF && raw[1] == 0xD8)
            {
                bytes = raw;
                return true;
            }

            if (raw.Length > 8 && raw[0] == 0x89 && raw[1] == 0x50)
            {
                bytes = raw;
                return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }
}
