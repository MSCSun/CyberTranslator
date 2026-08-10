using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("RolePermission")]
public sealed class RolePermissionEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid RoleId { get; set; }

    public Guid PermissionId { get; set; }
}

