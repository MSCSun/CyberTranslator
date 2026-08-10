using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("UserRole")]
public sealed class UserRoleEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid RoleId { get; set; }

    public DateTime CreatedAt { get; set; }
}

