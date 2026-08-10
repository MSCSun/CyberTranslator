using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("FanqieCredential")]
public sealed class FanqieCredentialEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid UserId { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = false)]
    public string EncryptedCookie { get; set; } = string.Empty;

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = false)]
    public string EncryptedCsrfToken { get; set; } = string.Empty;

    public DateTime? ExpiresAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

[SugarTable("FanqieBookBinding")]
public sealed class FanqieBookBindingEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid NovelId { get; set; }

    [SugarColumn(Length = 64, IsNullable = false)]
    public string FanqieBookId { get; set; } = string.Empty;

    [SugarColumn(Length = 300, IsNullable = true)]
    public string? FanqieBookName { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? DefaultVolumeId { get; set; }

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? DefaultVolumeName { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? LastSyncedAt { get; set; }

    /// <summary>0=连载小说 1=短故事</summary>
    [SugarColumn(DefaultValue = "0")]
    public int ContentKind { get; set; }
}

/// <summary>
/// Status: 0=Pending 1=Running 2=Success 3=Failed 4=Cancelled
/// Mode: draft / immediate / scheduled
/// </summary>
[SugarTable("FanqiePublishTask")]
public sealed class FanqiePublishTaskEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid NovelId { get; set; }

    public Guid ChapterId { get; set; }

    public int ChapterNumber { get; set; }

    [SugarColumn(Length = 64, IsNullable = false)]
    public string FanqieBookId { get; set; } = string.Empty;

    [SugarColumn(Length = 20, IsNullable = false)]
    public string Mode { get; set; } = "draft";

    public int Status { get; set; }

    public DateTime ScheduledUploadAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? FanqiePublishAt { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? FanqieItemId { get; set; }

    [SugarColumn(Length = 300, IsNullable = true)]
    public string? ChapterTitle { get; set; }

    public int WordCount { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? LastError { get; set; }

    public int RetryCount { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? CompletedAt { get; set; }
}

