namespace CyberTranslator.Business.Knowledge.Models;

public sealed record GraphExtractPayload(
    IReadOnlyList<GraphExtractEntity> Entities,
    IReadOnlyList<GraphExtractRelation> Relations);
