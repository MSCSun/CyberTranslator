using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("RefreshToken")]
public sealed class RefreshTokenEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(Length = 128, IsNullable = false)]
    public string TokenHash { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? RevokedAt { get; set; }

    [SugarColumn(Length = 128, IsNullable = true)]
    public string? ReplacedByTokenHash { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? SessionId { get; set; }
}

