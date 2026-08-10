using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>
/// 系统操作日志。记录格式：用户 + 时间 + 操作内容 + 操作结果
/// </summary>
[SugarTable("SystemOperationLog")]
public sealed class SystemOperationLogEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? UserId { get; set; }

    [SugarColumn(Length = 120, IsNullable = true)]
    public string? UserDisplay { get; set; }

    [SugarColumn(Length = 256, IsNullable = true)]
    public string? UserEmail { get; set; }

    [SugarColumn(Length = 500, IsNullable = false)]
    public string OperationContent { get; set; } = string.Empty;

    [SugarColumn(Length = 100, IsNullable = false)]
    public string Result { get; set; } = string.Empty;

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? ResultDetail { get; set; }

    [SugarColumn(Length = 50, IsNullable = true)]
    public string? Module { get; set; }

    [SugarColumn(Length = 16, IsNullable = true)]
    public string? HttpMethod { get; set; }

    [SugarColumn(Length = 300, IsNullable = true)]
    public string? RequestPath { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? IpAddress { get; set; }

    public DateTime CreatedAt { get; set; }
}

