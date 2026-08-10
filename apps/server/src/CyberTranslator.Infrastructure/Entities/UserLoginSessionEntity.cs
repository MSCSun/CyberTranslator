using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

/// <summary>
/// 用户登录会话。Status: 1=活跃会话 2=已退出 3=已强制下线。
/// 「在线」展示另需 LastActiveAt 在空闲窗口内，且 refresh token 未失效。
/// </summary>
[SugarTable("UserLoginSession")]
public sealed class UserLoginSessionEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? RefreshTokenId { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? IpAddress { get; set; }

    [SugarColumn(Length = 512, IsNullable = true)]
    public string? UserAgent { get; set; }

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? ClientSource { get; set; }

    [SugarColumn(Length = 256, IsNullable = true)]
    public string? LoginLocation { get; set; }

    [SugarColumn(Length = 80, IsNullable = true)]
    public string? Country { get; set; }

    [SugarColumn(Length = 80, IsNullable = true)]
    public string? Region { get; set; }

    [SugarColumn(Length = 80, IsNullable = true)]
    public string? City { get; set; }

    public int Status { get; set; } = 1;

    public DateTime LoginAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? LastActiveAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? LogoutAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? RevokedByUserId { get; set; }
}

