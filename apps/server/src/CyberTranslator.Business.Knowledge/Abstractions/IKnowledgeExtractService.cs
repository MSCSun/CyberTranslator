namespace CyberTranslator.Business.Knowledge.Abstractions;

public interface IKnowledgeExtractService
{
    Task<KnowledgeExtractResult> ExtractDocumentAsync(string title, string textSample, CancellationToken ct);
}
