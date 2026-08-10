namespace CyberTranslator.Business.Knowledge.Abstractions;

public interface IKnowledgeModalityRouter
{
    Task<ParsedAssetTree> BuildTreeAsync(
        string storagePath,
        string fileName,
        string? mimeType,
        string workDir,
        CancellationToken ct);
}
