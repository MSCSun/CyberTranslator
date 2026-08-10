using System.Text;
using CyberTranslator.Business.Knowledge.Abstractions;
using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Core.Llm;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Business.Knowledge.Services;

/// <summary>
/// 本地 Ollama 多模态 OCR（默认 qwen2.5vl）。
/// 不依赖阿里云；入库扫描件 / 纯图片时由 <see cref="CompositeLayoutOcrClient"/> 调度。
/// </summary>
public sealed class OllamaLayoutOcrClient
{
    private const string OcrPrompt = """
请对图片做文字识别（OCR）。要求：
1. 按正常阅读顺序输出图中全部可见文字；
2. 尽量保留原有换行与段落；
3. 表格用空格或换行对齐即可；
4. 不要描述画面、不要解释、不要添加 Markdown 标题或前后缀；
5. 若几乎没有文字，只输出空字符串。
""";

    private readonly ILLMClient _llm;
    private readonly KnowledgeLocalOcrOptions _options;
    private readonly ILogger<OllamaLayoutOcrClient> _logger;

    public OllamaLayoutOcrClient(
        ILLMClient llm,
        IOptions<KnowledgeOptions> knowledge,
        ILogger<OllamaLayoutOcrClient> logger)
    {
        _llm = llm;
        _options = knowledge.Value.LocalOcr;
        _logger = logger;
    }

    public bool IsEnabled =>
        _options.Enabled && !string.IsNullOrWhiteSpace(_options.Model);

    public async Task<LayoutOcrResult?> ParseAsync(string filePath, string fileName, CancellationToken ct)
    {
        if (!IsEnabled || !File.Exists(filePath))
            return null;

        try
        {
            var title = Path.GetFileNameWithoutExtension(fileName);
            var pages = LayoutOcrImageExtractor.Extract(
                filePath, fileName, _options.MaxImagesPerDocument, _logger);

            if (pages.Count == 0)
            {
                _logger.LogWarning("Local OCR: no images extracted from {File}", fileName);
                return null;
            }

            var recognized = new List<(int Page, string Text)>();
            var index = 0;
            foreach (var (page, bytes) in pages)
            {
                ct.ThrowIfCancellationRequested();
                index++;
                if (index > _options.MaxImagesPerDocument) break;
                if (bytes.Length < _options.MinImageBytes) continue;

                var text = await RecognizeImageBytesAsync(bytes, InferMime(bytes, fileName), ct);
                if (!string.IsNullOrWhiteSpace(text))
                    recognized.Add((page, text.Trim()));
            }

            if (recognized.Count == 0) return null;
            return BuildResult(title, recognized);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Local OCR (Ollama/{Model}) failed for {File}", _options.Model, fileName);
            return null;
        }
    }

    private async Task<string?> RecognizeImageBytesAsync(byte[] imageBytes, string mime, CancellationToken ct)
    {
        // 过大图对本地 VL 压力大，简单跳过（与云 OCR 类似量级）
        if (imageBytes.Length > 12 * 1024 * 1024)
        {
            _logger.LogWarning("Local OCR skip image > 12MB ({Size})", imageBytes.Length);
            return null;
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Max(30, _options.TimeoutSeconds)));

        var image = new VisionImageInput(imageBytes, mime);
        var text = await _llm.SendWithImagesAsync(
            OcrPrompt,
            [image],
            timeoutCts.Token,
            model: _options.Model.Trim(),
            temperature: _options.Temperature,
            maxTokens: _options.MaxTokens);

        text = NormalizeOcrOutput(text);
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    /// <summary>去掉模型偶发的解释性前后缀。</summary>
    internal static string NormalizeOcrOutput(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var t = text.Trim();
        // 常见废话行
        string[] noisePrefixes =
        [
            "以下是识别结果",
            "识别结果如下",
            "图片中的文字如下",
            "OCR结果",
            "OCR 结果"
        ];
        foreach (var p in noisePrefixes)
        {
            if (t.StartsWith(p, StringComparison.OrdinalIgnoreCase))
            {
                var idx = t.IndexOfAny(['\n', '：', ':']);
                if (idx > 0 && idx < 40) t = t[(idx + 1)..].Trim();
            }
        }

        return t;
    }

    private static string InferMime(byte[] bytes, string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (ext is ".png") return "image/png";
        if (ext is ".jpg" or ".jpeg") return "image/jpeg";
        if (ext is ".webp") return "image/webp";
        if (ext is ".gif") return "image/gif";
        if (ext is ".bmp") return "image/bmp";
        if (bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8) return "image/jpeg";
        if (bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 0x50) return "image/png";
        return "image/png";
    }

    private static LayoutOcrResult BuildResult(string title, List<(int Page, string Text)> pages)
    {
        var blocks = new List<LayoutOcrBlock>();
        var md = new StringBuilder();
        foreach (var (page, text) in pages.OrderBy(p => p.Page))
        {
            md.AppendLine($"## 第{page}页");
            md.AppendLine(text);
            md.AppendLine();
            blocks.Add(new LayoutOcrBlock(page, $"第{page}页", "ocr", text, null, null));
        }

        return new LayoutOcrResult(md.ToString().Trim(), title, blocks, "ollama_vl_ocr");
    }
}
