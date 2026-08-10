namespace CyberTranslator.Business.Knowledge.Services.Parsers;

/// <summary>独立图片：占位文本；实际 OCR/描述由 ModalityRouter + LayoutOcr 处理。</summary>
public sealed class ImageDocumentParser : IDocumentParser
{
    private static readonly string[] Exts =
        [".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp", ".tif", ".tiff"];

    public bool CanParse(string fileName, string? mimeType)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (Exts.Contains(ext)) return true;
        return mimeType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ?? false;
    }

    public Task<ParsedDocument> ParseAsync(Stream stream, string fileName, CancellationToken ct)
    {
        var title = Path.GetFileNameWithoutExtension(fileName);
        var text = $"图片资料：{title}\n（请启用 Knowledge:LocalOcr（qwen2.5vl）或 AliyunOcr 以提取图内文字。）";
        return Task.FromResult(new ParsedDocument(title, text, "zh", [("p1", text)]));
    }
}
