using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Abstractions;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Business.Knowledge.Services;

public sealed class KnowledgeImageCaptionService : IKnowledgeImageCaptionService
{
    private const string Prompt = """
请用中文简要描述这张学习资料中的插图，便于检索与问答时作为「示例图片」引用。
输出 2～5 句，包含：画面主要内容、图中可见的关键文字/标签、可能的用途或知识点。
不要编造图中看不到的细节；不要输出 Markdown 标题。
""";

    private readonly IModelRouter _modelRouter;
    private readonly KnowledgeOptions _options;
    private readonly ILogger<KnowledgeImageCaptionService> _logger;

    public KnowledgeImageCaptionService(
        IModelRouter IModelRouter,
        IOptions<KnowledgeOptions> options,
        ILogger<KnowledgeImageCaptionService> logger)
    {
        _modelRouter = IModelRouter;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<int> CaptionImagesAsync(
        Guid userId,
        ParsedAssetTree tree,
        string workDir,
        CancellationToken ct,
        Action<string>? onWarning = null)
    {
        if (!_options.ImageCaption.Enabled)
            return 0;

        var blocks = tree.Units
            .SelectMany(u => u.Blocks)
            .Where(b => string.Equals(b.Modality, "image", StringComparison.OrdinalIgnoreCase)
                        && !string.IsNullOrWhiteSpace(b.AssetPath))
            .Take(_options.ImageCaption.MaxImagesPerDocument)
            .ToList();

        if (blocks.Count == 0)
            return 0;

        ResolvedModel? resolved = null;
        try
        {
            resolved = await _modelRouter.ResolveWithInfoAsync(userId, ModelPurpose.KnowledgeVision, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Resolve KnowledgeVision failed; using placeholder captions");
            onWarning?.Invoke("视觉模型未就绪，插图已保存但未自动描述。");
        }

        var captioned = 0;
        foreach (var block in blocks)
        {
            ct.ThrowIfCancellationRequested();
            var abs = Path.IsPathRooted(block.AssetPath!)
                ? block.AssetPath!
                : Path.GetFullPath(Path.Combine(workDir, block.AssetPath!));

            var nearby = block.CaptionHint;
            if (!File.Exists(abs))
            {
                block.Content = BuildPlaceholder(nearby, "文件缺失");
                onWarning?.Invoke($"插图文件不存在：{block.AssetPath}");
                continue;
            }

            if (resolved is null)
            {
                block.Content = BuildPlaceholder(nearby, null);
                continue;
            }

            try
            {
                var image = VisionImageInput.FromFile(abs);
                // 跳过无法被常见视觉模型识别的原始二进制
                if (image.MimeType is "application/octet-stream"
                    || Path.GetExtension(abs).Equals(".bin", StringComparison.OrdinalIgnoreCase))
                {
                    block.Content = BuildPlaceholder(nearby, "格式未解码");
                    continue;
                }

                var prompt = string.IsNullOrWhiteSpace(nearby) || nearby is "插图" or "示例图片"
                    ? Prompt
                    : Prompt + "\n上下文（邻近正文，可能不准确）：" + nearby;

                var text = await resolved.Client.SendWithImagesAsync(
                    prompt,
                    [image],
                    ct,
                    resolved.ModelName,
                    temperature: 0.2,
                    maxTokens: _options.ImageCaption.MaxTokens);

                text = text?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(text))
                {
                    block.Content = BuildPlaceholder(nearby, "模型返回空");
                    onWarning?.Invoke($"插图描述为空：{block.AssetPath}");
                }
                else
                {
                    block.Content = text;
                    block.CaptionHint = "示例图片";
                    captioned++;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Caption failed for {Asset}", block.AssetPath);
                var reason = "描述失败";
                if (ex.Message.Contains("image input is not supported", StringComparison.OrdinalIgnoreCase)
                    || ex.Message.Contains("mmproj", StringComparison.OrdinalIgnoreCase))
                {
                    reason = "当前模型不支持图片";
                    onWarning?.Invoke(
                        $"插图描述失败：{Path.GetFileName(block.AssetPath)}（模型不支持视觉输入；请为「知识库·插图描述」配置视觉模型，或设置 Ollama:VisionModel）");
                }
                else
                {
                    onWarning?.Invoke($"插图描述失败：{Path.GetFileName(block.AssetPath)}（{ex.Message}）");
                }

                block.Content = BuildPlaceholder(nearby, reason);
            }
        }

        return captioned;
    }

    private static string BuildPlaceholder(string? nearby, string? reason)
    {
        var suffix = string.IsNullOrWhiteSpace(reason) ? "" : $"（{reason}）";
        if (!string.IsNullOrWhiteSpace(nearby) && nearby is not ("插图" or "示例图片"))
            return $"示例图片{suffix}。邻近文本：{nearby}";
        return $"示例图片（未自动描述）{suffix}";
    }
}
