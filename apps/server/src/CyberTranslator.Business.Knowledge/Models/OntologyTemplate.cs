namespace CyberTranslator.Business.Knowledge.Models;

public sealed record OntologyTemplate(
    string Code,
    string Name,
    IReadOnlyList<string> EntityTypes,
    IReadOnlyList<string> RelationTypes,
    IReadOnlyList<string> FieldHints);
