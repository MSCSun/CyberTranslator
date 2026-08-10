using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("DramaProvider")]
public sealed class DramaProviderEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(Length = 50, IsNullable = false)]
    public string ProviderName { get; set; } = string.Empty;

    /// <summary>Image | Video。本期出图使用 Image。</summary>
    [SugarColumn(Length = 20, IsNullable = false)]
    public string Purpose { get; set; } = DramaProviderPurpose.Image;

    [SugarColumn(Length = 500, IsNullable = false)]
    public string ApiBaseUrl { get; set; } = string.Empty;

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? ApiKey { get; set; }

    /// <summary>火山引擎 Secret Access Key 等（可空）。</summary>
    [SugarColumn(Length = 500, IsNullable = true)]
    public string? ApiSecret { get; set; }

    [SugarColumn(Length = 200, IsNullable = true)]
    public string? ModelName { get; set; }

    public bool IsEnabled { get; set; } = true;

    public int Priority { get; set; }

    public int TimeoutSeconds { get; set; } = 600;

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}

public static class DramaProviderPurpose
{
    public const string Image = "Image";
    public const string Video = "Video";

    public static string Normalize(string? purpose) =>
        string.Equals(purpose?.Trim(), Video, StringComparison.OrdinalIgnoreCase) ? Video : Image;
}

