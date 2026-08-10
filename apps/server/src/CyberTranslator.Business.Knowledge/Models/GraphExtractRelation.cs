namespace CyberTranslator.Business.Knowledge.Models;

public sealed record GraphExtractRelation(
    string Type,
    string FromName,
    string ToName,
    int? EvidenceChunkIndex = null);
