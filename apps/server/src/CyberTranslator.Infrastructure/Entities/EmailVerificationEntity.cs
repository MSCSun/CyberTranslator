using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("EmailVerification")]
public sealed class EmailVerificationEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    [SugarColumn(Length = 256, IsNullable = false)]
    public string Email { get; set; } = string.Empty;

    [SugarColumn(Length = 20, IsNullable = false)]
    public string Code { get; set; } = string.Empty;

    [SugarColumn(Length = 50, IsNullable = false)]
    public string Purpose { get; set; } = string.Empty;

    public DateTime ExpireTime { get; set; }

    public bool IsUsed { get; set; }

    public DateTime CreatedAt { get; set; }
}

