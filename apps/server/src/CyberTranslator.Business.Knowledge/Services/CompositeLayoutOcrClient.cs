using CyberTranslator.Business.Knowledge.Abstractions;
using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Business.Knowledge.Services;

/// <summary>
/// OCR 调度：本地 Ollama VL（qwen2.5vl 等）与阿里云市场 OCR。
/// 默认优先本地；本地失败且阿里云已启用时回退。
/// </summary>
public sealed class CompositeLayoutOcrClient : ILayoutOcrClient
{
    private readonly OllamaLayoutOcrClient _local;
    private readonly LayoutOcrClient _aliyun;
    private readonly KnowledgeLocalOcrOptions _localOptions;
    private readonly ILogger<CompositeLayoutOcrClient> _logger;

    public CompositeLayoutOcrClient(
        OllamaLayoutOcrClient local,
        LayoutOcrClient aliyun,
        IOptions<KnowledgeOptions> knowledge,
        ILogger<CompositeLayoutOcrClient> logger)
    {
        _local = local;
        _aliyun = aliyun;
        _localOptions = knowledge.Value.LocalOcr;
        _logger = logger;
    }

    public bool IsEnabled => _local.IsEnabled || _aliyun.IsEnabled;

    public async Task<LayoutOcrResult?> ParseAsync(string filePath, string fileName, CancellationToken ct)
    {
        if (!IsEnabled) return null;

        var preferLocal = _local.IsEnabled
                          && (_localOptions.PreferOverAliyun || !_aliyun.IsEnabled);

        if (preferLocal)
        {
            var local = await _local.ParseAsync(filePath, fileName, ct);
            if (local is not null) return local;

            if (_aliyun.IsEnabled)
            {
                _logger.LogInformation(
                    "Local OCR returned empty for {File}; falling back to Aliyun OCR.", fileName);
                return await _aliyun.ParseAsync(filePath, fileName, ct);
            }

            return null;
        }

        if (_aliyun.IsEnabled)
        {
            var cloud = await _aliyun.ParseAsync(filePath, fileName, ct);
            if (cloud is not null) return cloud;

            if (_local.IsEnabled)
            {
                _logger.LogInformation(
                    "Aliyun OCR returned empty for {File}; falling back to local VL OCR.", fileName);
                return await _local.ParseAsync(filePath, fileName, ct);
            }
        }

        return null;
    }
}
