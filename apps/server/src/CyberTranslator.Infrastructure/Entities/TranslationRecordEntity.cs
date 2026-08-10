using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("TranslationRecord")]
public sealed class TranslationRecordEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)")]
    public string SourceText { get; set; } = string.Empty;

    [SugarColumn(ColumnDataType = "nvarchar(max)")]
    public string TranslatedText { get; set; } = string.Empty;

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? CorrectedText { get; set; }

    [SugarColumn(Length = 20)]
    public string SourceLang { get; set; } = string.Empty;

    [SugarColumn(Length = 20)]
    public string TargetLang { get; set; } = string.Empty;

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? AudioFilePath { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? TranslatedAudioPath { get; set; }

    [SugarColumn(Length = 100)]
    public string ModelName { get; set; } = string.Empty;

    [SugarColumn(IsNullable = true)]
    public double? QualityScore { get; set; }

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? VectorId { get; set; }

    public bool IsFavorite { get; set; }

    public DateTime CreatedAt { get; set; }
}

