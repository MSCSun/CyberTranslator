using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services;

public interface ISensitiveWordCheckReporter
{
    Task OnChapterStartAsync(int index, int total, ChapterSensitiveWordResult chapterPlaceholder, CancellationToken ct);
    Task OnPhaseAsync(int chapterNumber, string phase, CancellationToken ct);
    Task OnAiStreamAsync(string operation, string text, CancellationToken ct);
    Task OnAiStreamDoneAsync(string operation, CancellationToken ct);
    Task OnChapterDoneAsync(ChapterSensitiveWordResult chapter, CancellationToken ct);
}
