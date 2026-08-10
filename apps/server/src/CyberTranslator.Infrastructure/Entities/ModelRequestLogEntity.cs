using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>
/// 模型请求日志表，记录每次 LLM 调用的请求/响应/耗时/Token 用量。
/// </summary>
[SugarTable("ModelRequestLog")]
public sealed class ModelRequestLogEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    /// <summary>发起调用的用户</summary>
    [SugarColumn(IsNullable = true)]
    public Guid? UserId { get; set; }

    /// <summary>关联的供应商配置（本地 Ollama 回退时可为 Empty）</summary>
    public Guid ProviderId { get; set; }

    /// <summary>用途：Translation / Writing / UiPrototype 等</summary>
    [SugarColumn(Length = 80, IsNullable = true)]
    public string? Purpose { get; set; }

    /// <summary>实际模型名</summary>
    [SugarColumn(Length = 200, IsNullable = true)]
    public string? ModelName { get; set; }

    /// <summary>关联的小说（可选）</summary>
    [SugarColumn(IsNullable = true)]
    public Guid? NovelId { get; set; }

    /// <summary>调用类型：Send / Stream 等</summary>
    [SugarColumn(Length = 80, IsNullable = false)]
    public string CallType { get; set; } = string.Empty;

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? PromptPreview { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? ResponsePreview { get; set; }

    public int TokensIn { get; set; }

    public int TokensOut { get; set; }

    public bool Success { get; set; }

    [SugarColumn(Length = 2000, IsNullable = true)]
    public string? ErrorMessage { get; set; }

    public int DurationMs { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

