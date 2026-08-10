namespace CyberTranslator.Business.Knowledge.Abstractions;

public interface IDocumentImageExtractor
{
    Task<IReadOnlyList<ExtractedDocImage>> ExtractAsync(
        string storagePath,
        string fileName,
        string workDir,
        KnowledgeImageCaptionOptions options,
        CancellationToken ct);
}
