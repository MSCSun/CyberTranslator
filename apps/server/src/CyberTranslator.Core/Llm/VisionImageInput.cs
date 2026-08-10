namespace CyberTranslator.Core.Llm;

/// <summary>多模态输入图片（路径或原始字节）。</summary>
public sealed record VisionImageInput(
    byte[] Bytes,
    string MimeType,
    string? FileName = null)
{
    public static VisionImageInput FromFile(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var mime = ext switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            ".bmp" => "image/bmp",
            _ => "application/octet-stream"
        };
        return new VisionImageInput(bytes, mime, Path.GetFileName(path));
    }

    public string ToDataUrl()
    {
        var b64 = Convert.ToBase64String(Bytes);
        return $"data:{MimeType};base64,{b64}";
    }
}

