using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Abstractions;
using System.Text.Json;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Business.Knowledge.Services;

public sealed class KnowledgeExtractService : IKnowledgeExtractService
{
    private readonly ILLMClient _ollama;
    private readonly KnowledgeOptions _options;
    private readonly ILogger<KnowledgeExtractService> _logger;

    public KnowledgeExtractService(
        ILLMClient ollama,
        IOptions<KnowledgeOptions> options,
        ILogger<KnowledgeExtractService> logger)
    {
        _ollama = ollama;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<KnowledgeExtractResult> ExtractDocumentAsync(string title, string textSample, CancellationToken ct)
    {
        var sample = textSample.Length > 6000 ? textSample[..6000] : textSample;
        var fallback = Fallback(title, sample);

        try
        {
            var prompt = $$"""
你是知识库文档元数据助手。根据给定文档标题与正文摘录，输出严格 JSON（不要 markdown）：
{"title":"文档标题","contentShape":"技术文档|法规|教程|素材|其他","tags":["标签1","标签2"],"summary":"100字内中文摘要","entities":["实体"],"language":"zh|en"}

说明：contentShape 表示内容形态（非行业分区），会写入标签；不要臆造行业类别。

标题：{{title}}
正文摘录：
{{sample}}
""";

            var raw = await _ollama.SendAsync(
                prompt,
                jsonMode: true,
                ct,
                model: _options.ExtractModel,
                temperature: 0.2,
                maxTokens: 800);

            using var doc = JsonDocument.Parse(ExtractJson(raw));
            var root = doc.RootElement;
            var extractedTitle = root.TryGetProperty("title", out var t) ? t.GetString() : null;
            var shape = root.TryGetProperty("contentShape", out var cs) ? cs.GetString()
                : root.TryGetProperty("category", out var c) ? c.GetString() : null;
            var summary = root.TryGetProperty("summary", out var s) ? s.GetString() : null;
            var language = root.TryGetProperty("language", out var l) ? l.GetString() : null;
            var tags = ReadStringArray(root, "tags");
            var entities = ReadStringArray(root, "entities");
            var normalizedShape = NormalizeShape(shape) ?? fallback.Category;

            return new KnowledgeExtractResult(
                string.IsNullOrWhiteSpace(extractedTitle) ? fallback.Title : extractedTitle!.Trim(),
                normalizedShape,
                tags.Count > 0 ? tags : fallback.Tags,
                string.IsNullOrWhiteSpace(summary) ? fallback.Summary : summary!.Trim(),
                entities.Count > 0 ? entities : fallback.Entities,
                string.IsNullOrWhiteSpace(language) ? fallback.Language : language!.Trim());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Knowledge extract via Ollama failed; using rule-based fallback.");
            return fallback;
        }
    }

    private static KnowledgeExtractResult Fallback(string title, string sample)
    {
        var tags = new List<string>();
        foreach (var token in new[] { "API", "教程", "法规", "素材", "配置", "架构", "提示词", "漫剧", "音乐" })
        {
            if (sample.Contains(token, StringComparison.OrdinalIgnoreCase) ||
                title.Contains(token, StringComparison.OrdinalIgnoreCase))
                tags.Add(token);
        }

        if (tags.Count == 0) tags.Add("未分类");
        var summary = sample.Length > 120 ? sample[..120].Trim() + "…" : sample.Trim();
        var cjk = sample.Count(ch => ch is >= '\u4e00' and <= '\u9fff');
        var lang = cjk > sample.Length * 0.1 ? "zh" : "en";
        var category = sample.Contains("教程") || title.Contains("教程") ? "教程"
            : sample.Contains("法") || title.Contains("法规") ? "法规"
            : sample.Contains("素材") ? "素材"
            : "其他";

        return new KnowledgeExtractResult(title, category, tags.Take(8).ToList(), summary, [], lang);
    }

    private static string NormalizeShape(string? category)
    {
        if (string.IsNullOrWhiteSpace(category)) return "其他";
        var allowed = new[] { "技术文档", "法规", "教程", "素材", "其他" };
        foreach (var a in allowed)
        {
            if (category.Contains(a, StringComparison.OrdinalIgnoreCase))
                return a;
        }

        return "其他";
    }

    private static List<string> ReadStringArray(JsonElement root, string name)
    {
        var list = new List<string>();
        if (!root.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.Array)
            return list;

        foreach (var item in el.EnumerateArray())
        {
            var v = ReadFlexibleString(item);
            if (!string.IsNullOrWhiteSpace(v)) list.Add(v);
        }

        return list.Distinct(StringComparer.OrdinalIgnoreCase).Take(12).ToList();
    }

    /// <summary>
    /// 兼容模型把 tags/entities 写成字符串、数字，或 {"name":"..."} / {"text":"..."} 对象。
    /// </summary>
    private static string? ReadFlexibleString(JsonElement item)
    {
        switch (item.ValueKind)
        {
            case JsonValueKind.String:
                return item.GetString()?.Trim();
            case JsonValueKind.Number:
                return item.ToString().Trim();
            case JsonValueKind.True:
                return "true";
            case JsonValueKind.False:
                return "false";
            case JsonValueKind.Object:
                foreach (var key in new[] { "name", "text", "value", "label", "tag", "entity", "title" })
                {
                    if (item.TryGetProperty(key, out var prop))
                    {
                        var nested = ReadFlexibleString(prop);
                        if (!string.IsNullOrWhiteSpace(nested)) return nested;
                    }
                }

                // 单属性对象：取第一个可用标量
                foreach (var prop in item.EnumerateObject())
                {
                    var nested = ReadFlexibleString(prop.Value);
                    if (!string.IsNullOrWhiteSpace(nested)) return nested;
                }

                return null;
            default:
                return null;
        }
    }

    private static string ExtractJson(string raw)
    {
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        if (start >= 0 && end > start)
            return raw[start..(end + 1)];
        return raw;
    }
}
