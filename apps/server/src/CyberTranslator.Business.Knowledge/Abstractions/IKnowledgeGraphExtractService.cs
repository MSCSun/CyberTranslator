using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Business.Knowledge.Abstractions;

public interface IKnowledgeGraphExtractService
{
    Task<GraphExtractPayload> ExtractAsync(
        OntologyTemplate ontology,
        IReadOnlyList<KnowledgeChunkEntity> chunks,
        string documentTitle,
        CancellationToken ct);
}
