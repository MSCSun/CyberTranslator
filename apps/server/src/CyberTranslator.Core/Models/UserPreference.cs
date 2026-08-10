namespace CyberTranslator.Core.Models;

public sealed record UserPreference(
    Guid UserId,
    string DefaultSourceLang,
    string DefaultTargetLang,
    double SpeechRate,
    string VoiceName,
    string DefaultModelName,
    bool AutoPlayTranslatedAudio,
    bool EnableDesktopNotification);
