using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Abstractions;
using System.Text;
using System.Text.Json;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Business.Knowledge.Services;

/// <summary>
/// 阿里云市场通用 OCR（APPCODE 鉴权，对齐官网 ocr_general 示例）。
/// Host/Path 默认：tysbgpu.market.alicloudapi.com + /api/predict/ocr_general
/// 商品：https://market.aliyun.com/detail/cmapi020020
/// 对外入口请用 <see cref="CompositeLayoutOcrClient"/>（可本地 qwen2.5vl + 云回退）。
/// </summary>
public sealed class LayoutOcrClient
{
    private readonly HttpClient _http;
    private readonly KnowledgeAliyunOcrOptions _options;
    private readonly ILogger<LayoutOcrClient> _logger;

    public LayoutOcrClient(
        IHttpClientFactory httpClientFactory,
        IOptions<KnowledgeOptions> knowledge,
        ILogger<LayoutOcrClient> logger)
    {
        _options = knowledge.Value.AliyunOcr;
        _logger = logger;
        _http = httpClientFactory.CreateClient(nameof(LayoutOcrClient));
        _http.Timeout = TimeSpan.FromSeconds(Math.Max(30, _options.TimeoutSeconds));
    }

    public bool IsEnabled =>
        _options.Enabled
        && !string.IsNullOrWhiteSpace(_options.AppCode)
        && !string.IsNullOrWhiteSpace(_options.Host)
        && !string.IsNullOrWhiteSpace(_options.Path);

    public async Task<LayoutOcrResult?> ParseAsync(string filePath, string fileName, CancellationToken ct)
    {
        if (!IsEnabled || !File.Exists(filePath))
            return null;

        try
        {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            var title = Path.GetFileNameWithoutExtension(fileName);

            // PDF / 图片：抽图逐页 OCR（云市场接口一般为图片，不直接收 PDF）
            var pages = LayoutOcrImageExtractor.Extract(
                filePath, fileName, _options.MaxImagesPerDocument, _logger);
            if (pages.Count == 0)
            {
                _logger.LogWarning("Aliyun OCR: no images extracted from {File}", fileName);
                return null;
            }

            if (LayoutOcrImageExtractor.IsImageExt(ext) && pages.Count == 1)
            {
                var text = await RecognizeImageBytesAsync(pages[0].Bytes, ct);
                if (string.IsNullOrWhiteSpace(text)) return null;
                return BuildResult(title, [(1, text!)]);
            }

            var recognized = new List<(int Page, string Text)>();
            var index = 0;
            foreach (var (page, bytes) in pages)
            {
                ct.ThrowIfCancellationRequested();
                index++;
                if (index > _options.MaxImagesPerDocument) break;
                if (bytes.Length < _options.MinImageBytes) continue;

                var text = await RecognizeImageBytesAsync(bytes, ct);
                if (!string.IsNullOrWhiteSpace(text))
                    recognized.Add((page, text));
            }

            if (recognized.Count == 0) return null;
            return BuildResult(title, recognized);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            _logger.LogWarning(ex, "Aliyun OCR unreachable at {Host}{Path}", _options.Host, _options.Path);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Aliyun OCR parse error for {File}", fileName);
            return null;
        }
    }

    private async Task<string?> RecognizeImageBytesAsync(byte[] imageBytes, CancellationToken ct)
    {
        // 过大时简单跳过（云市场常见限制约数 MB）
        if (imageBytes.Length > 8 * 1024 * 1024)
        {
            _logger.LogWarning("Aliyun OCR skip image > 8MB ({Size})", imageBytes.Length);
            return null;
        }

        // 与官网示例一致：
        // {"image":"<base64>","configure":{"output_prob":true,"output_keypoints":false,"skip_detection":false,"dir_assure":false}}
        var body = new Dictionary<string, object?>
        {
            ["image"] = Convert.ToBase64String(imageBytes),
            ["configure"] = new Dictionary<string, object?>
            {
                ["output_prob"] = _options.OutputProb,
                ["output_keypoints"] = _options.OutputKeypoints,
                ["skip_detection"] = _options.SkipDetection,
                ["dir_assure"] = _options.DirAssure
            }
        };

        var url = _options.Host.TrimEnd('/') + "/" + _options.Path.TrimStart('/');
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.TryAddWithoutValidation("Authorization", "APPCODE " + _options.AppCode.Trim());
        request.Content = new StringContent(
            JsonSerializer.Serialize(body),
            Encoding.UTF8,
            "application/json");

        using var response = await _http.SendAsync(request, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Aliyun OCR HTTP {Status}: {Body}", (int)response.StatusCode, Truncate(raw, 400));
            return null;
        }

        return ExtractContent(raw);
    }

    /// <summary>
    /// 通用 OCR 成功体常见：{"success":true,"ret":[{"word":"...","rect":{...}}],"request_id":"..."}
    /// 兼容其它市场接口的 content / prism_wordsInfo。
    /// </summary>
    private static string? ExtractContent(string raw)
    {
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;

        if (root.TryGetProperty("success", out var success)
            && success.ValueKind == JsonValueKind.False)
            return null;

        if (root.TryGetProperty("ret", out var ret) && ret.ValueKind == JsonValueKind.Array)
        {
            var sb = new StringBuilder();
            foreach (var item in ret.EnumerateArray())
            {
                if (item.TryGetProperty("word", out var word) && word.ValueKind == JsonValueKind.String)
                    sb.AppendLine(word.GetString());
                else if (item.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                    sb.AppendLine(text.GetString());
            }

            var joined = sb.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(joined))
                return joined;
        }

        if (root.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String)
            return content.GetString();

        if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object
            && data.TryGetProperty("content", out var dc) && dc.ValueKind == JsonValueKind.String)
            return dc.GetString();

        if (root.TryGetProperty("prism_wordsInfo", out var words) && words.ValueKind == JsonValueKind.Array)
        {
            var sb = new StringBuilder();
            foreach (var w in words.EnumerateArray())
            {
                if (w.TryGetProperty("word", out var word) && word.ValueKind == JsonValueKind.String)
                    sb.AppendLine(word.GetString());
            }
            var text = sb.ToString().Trim();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }

        return null;
    }

    private LayoutOcrResult BuildResult(string title, List<(int Page, string Text)> pages)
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

        return new LayoutOcrResult(md.ToString().Trim(), title, blocks, "aliyun_market_ocr");
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max] + "…";
}
