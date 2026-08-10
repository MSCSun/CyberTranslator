namespace CyberTranslator.Business.Knowledge.Models;

public sealed record CreateKnowledgeSpaceRequest(string Name, string? Description, string? OntologyCode = null);
