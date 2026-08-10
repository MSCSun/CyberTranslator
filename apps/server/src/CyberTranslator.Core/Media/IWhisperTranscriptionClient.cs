namespace CyberTranslator.Core.Media;

public interface IWhisperTranscriptionClient
{
    Task<IReadOnlyList<WhisperSegment>> TranscribeAsync(string audioPath, CancellationToken ct);
    bool IsConfigured { get; }
}
