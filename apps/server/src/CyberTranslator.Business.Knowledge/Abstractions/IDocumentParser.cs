namespace CyberTranslator.Business.Knowledge.Abstractions;

public interface IDocumentParser
{
    bool CanParse(string fileName, string? mimeType);
    Task<ParsedDocument> ParseAsync(Stream stream, string fileName, CancellationToken ct);
}
