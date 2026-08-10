using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("MusicProvider")]
public sealed class MusicProviderEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(Length = 50, IsNullable = false)]
    public string ProviderName { get; set; } = string.Empty;

    [SugarColumn(Length = 300, IsNullable = false)]
    public string ApiBaseUrl { get; set; } = string.Empty;

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? ApiKey { get; set; }

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? ModelName { get; set; }

    public bool IsEnabled { get; set; } = true;

    public int Priority { get; set; }

    public int TimeoutSeconds { get; set; } = 600;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}

