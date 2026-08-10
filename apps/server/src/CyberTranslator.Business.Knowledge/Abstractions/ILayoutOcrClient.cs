namespace CyberTranslator.Business.Knowledge.Abstractions;

public interface ILayoutOcrClient
{
    bool IsEnabled { get; }
    Task<LayoutOcrResult?> ParseAsync(string filePath, string fileName, CancellationToken ct);
}
