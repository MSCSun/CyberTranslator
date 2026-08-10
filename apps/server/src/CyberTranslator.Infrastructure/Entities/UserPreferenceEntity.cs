using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("UserPreference")]
public sealed class UserPreferenceEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(Length = 20, IsNullable = true)]
    public string? DefaultSourceLang { get; set; }

    [SugarColumn(Length = 20, IsNullable = true)]
    public string? DefaultTargetLang { get; set; }

    public double SpeechRate { get; set; } = 1.0;

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? VoiceName { get; set; }

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? DefaultModelName { get; set; }

    [SugarColumn(Length = 50, IsNullable = false)]
    public string Theme { get; set; } = "cyberpunk";

    public bool AutoPlayTranslatedAudio { get; set; } = true;

    public bool EnableDesktopNotification { get; set; } = true;
}

