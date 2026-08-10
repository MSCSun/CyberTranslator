namespace CyberTranslator.Business.Knowledge.Models;

public sealed record GraphExtractEntity(
    string Type,
    string Name,
    Dictionary<string, string>? Props = null,
    int? EvidenceChunkIndex = null);
