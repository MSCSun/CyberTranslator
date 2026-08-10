namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeOntologyItem(
    string Code,
    string Name,
    IReadOnlyList<string> EntityTypes,
    IReadOnlyList<string> RelationTypes,
    IReadOnlyList<string> FieldHints);
