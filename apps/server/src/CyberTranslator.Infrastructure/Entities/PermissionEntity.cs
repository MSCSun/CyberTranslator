using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("Permission")]
public sealed class PermissionEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    [SugarColumn(Length = 80, IsNullable = false)]
    public string Code { get; set; } = string.Empty;

    [SugarColumn(Length = 120, IsNullable = false)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(Length = 50, IsNullable = false)]
    public string Module { get; set; } = string.Empty;

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; }
}

