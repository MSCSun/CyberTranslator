using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("TranslationFeedback")]
public sealed class TranslationFeedbackEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid TranslationRecordId { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)")]
    public string OriginalText { get; set; } = string.Empty;

    [SugarColumn(ColumnDataType = "nvarchar(max)")]
    public string CorrectedText { get; set; } = string.Empty;

    [SugarColumn(IsNullable = true)]
    public int? Rating { get; set; }

    [SugarColumn(Length = 1000, IsNullable = true)]
    public string? Comment { get; set; }

    public DateTime CreatedAt { get; set; }
}

