using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("CommonPhrase")]
public sealed class CommonPhraseEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)")]
    public string SourceText { get; set; } = string.Empty;

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? TranslatedText { get; set; }

    [SugarColumn(Length = 20)]
    public string SourceLang { get; set; } = string.Empty;

    [SugarColumn(Length = 20)]
    public string TargetLang { get; set; } = string.Empty;

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Tags { get; set; }

    public DateTime CreatedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}

