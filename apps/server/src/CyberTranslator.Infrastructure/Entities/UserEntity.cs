using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("User")]
public sealed class UserEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    [SugarColumn(Length = 256, IsNullable = false)]
    public string Email { get; set; } = string.Empty;

    [SugarColumn(Length = 512, IsNullable = false)]
    public string PasswordHash { get; set; } = string.Empty;

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? NickName { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? AvatarUrl { get; set; }

    [SugarColumn(Length = 50, IsNullable = false)]
    public string Role { get; set; } = "User";

    public int Status { get; set; } = 1;

    public bool EmailVerified { get; set; }

    /// <summary>临时游客账号（每次游客登录新建）。</summary>
    [SugarColumn(ColumnDataType = "bit", DefaultValue = "0", IsNullable = false)]
    public bool IsGuest { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? GuestExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? LastLoginAt { get; set; }
}

