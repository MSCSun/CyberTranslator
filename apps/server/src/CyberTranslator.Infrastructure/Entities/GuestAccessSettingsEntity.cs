using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("GuestAccessSettings")]
public sealed class GuestAccessSettingsEntity
{
    [SugarColumn(IsPrimaryKey = true, Length = 50)]
    public string Id { get; set; } = "default";

    /// <summary>是否允许游客登录。</summary>
    public bool Enabled { get; set; } = true;

    public DateTime UpdatedAt { get; set; }
}

