using CyberTranslator.Core.Llm; // TEMP stores may need Api interfaces
using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>
/// 模型供应商配置表。每个用户可配置多个远程模型供应商（DeepSeek、OpenAI 等），
/// 小说模块按 Priority 选择启用的供应商进行热插拔路由。
/// </summary>
[SugarTable("ModelProvider")]
public sealed class ModelProviderEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    /// <summary>归属用户（每个用户独立配置）</summary>
    public Guid UserId { get; set; }

    /// <summary>供应商标识：DeepSeek / OpenAI / Anthropic / Custom</summary>
    [SugarColumn(Length = 50, IsNullable = false)]
    public string ProviderName { get; set; } = string.Empty;

    /// <summary>API 基础地址，如 https://api.deepseek.com</summary>
    [SugarColumn(Length = 300, IsNullable = false)]
    public string ApiBaseUrl { get; set; } = string.Empty;

    /// <summary>API Key（建议后续迭代加密存储）</summary>
    [SugarColumn(Length = 500, IsNullable = true)]
    public string? ApiKey { get; set; }

    /// <summary>模型名称，如 deepseek-v4-pro / deepseek-chat / gpt-4o</summary>
    [SugarColumn(Length = 100, IsNullable = false)]
    public string ModelName { get; set; } = string.Empty;

    /// <summary>用途：Translation（翻译）/ Writing（写作）</summary>
    [SugarColumn(Length = 30, IsNullable = false)]
    public string Purpose { get; set; } = ModelPurpose.Writing;

    /// <summary>是否启用（热插拔开关）</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>优先级（数值越大越优先）。同一用户有多个启用供应商时，选最高优先级。</summary>
    public int Priority { get; set; } = 0;

    /// <summary>最大并发数（0 = 不限）</summary>
    public int MaxConcurrency { get; set; } = 1;

    /// <summary>请求超时秒数（写作/长流式任务建议 ≥600）</summary>
    public int TimeoutSeconds { get; set; } = 600;

    /// <summary>是否启用推理模式（DeepSeek thinking / OpenAI o1 等推理模型需要）</summary>
    public bool EnableThinking { get; set; } = false;

    /// <summary>推理深度：low / medium / high（仅 EnableThinking=true 时生效）</summary>
    [SugarColumn(Length = 20, IsNullable = true)]
    public string? ReasoningEffort { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}

