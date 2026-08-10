namespace CyberTranslator.Api.Options;

public sealed class JwtOptions
{
    public string Issuer { get; set; } = "CyberTranslator";
    public string Audience { get; set; } = "CyberTranslator.Desktop";
    public string SigningKey { get; set; } = "dev-only-change-this-signing-key-at-least-32-chars";
    public int AccessTokenMinutes { get; set; } = 60;
    public int RefreshTokenDays { get; set; } = 14;

    /// <summary>
    /// 登录管理「在线」判定：最后活跃超过该分钟数视为离线。
    /// 未配置时默认为 AccessTokenMinutes + 15。
    /// </summary>
    public int? OnlineIdleMinutes { get; set; }
}
