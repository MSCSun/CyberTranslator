using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("PublishPlatformCredential")]
public sealed class PublishPlatformCredentialEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid UserId { get; set; }

    [SugarColumn(Length = 32, IsPrimaryKey = true)]
    public string Platform { get; set; } = string.Empty;

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = false)]
    public string EncryptedSecretsJson { get; set; } = string.Empty;

    [SugarColumn(IsNullable = true)]
    public DateTime? ExpiresAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

[SugarTable("PublishPlatformBinding")]
public sealed class PublishPlatformBindingEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid NovelId { get; set; }

    [SugarColumn(Length = 32, IsNullable = false)]
    public string Platform { get; set; } = string.Empty;

    [SugarColumn(Length = 128, IsNullable = false)]
    public string RemoteId { get; set; } = string.Empty;

    [SugarColumn(Length = 300, IsNullable = true)]
    public string? RemoteName { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? RemoteMetaJson { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }
}

/// <summary>Status: 0=Pending 1=Running 2=Success 3=Failed 4=Cancelled</summary>
[SugarTable("PublishPlatformTask")]
public sealed class PublishPlatformTaskEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid NovelId { get; set; }

    public Guid ChapterId { get; set; }

    [SugarColumn(Length = 32, IsNullable = false)]
    public string Platform { get; set; } = string.Empty;

    [SugarColumn(Length = 20, IsNullable = false)]
    public string Mode { get; set; } = "draft";

    public int Status { get; set; }

    public DateTime ScheduledUploadAt { get; set; }

    [SugarColumn(Length = 300, IsNullable = true)]
    public string? ChapterTitle { get; set; }

    [SugarColumn(Length = 128, IsNullable = true)]
    public string? RemoteItemId { get; set; }

    public int WordCount { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? LastError { get; set; }

    public int RetryCount { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public DateTime? CompletedAt { get; set; }
}

