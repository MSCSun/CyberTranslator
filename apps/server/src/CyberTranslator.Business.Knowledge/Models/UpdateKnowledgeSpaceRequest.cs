namespace CyberTranslator.Business.Knowledge.Models;

public sealed record UpdateKnowledgeSpaceRequest(string? Name, string? Description, string? OntologyCode = null);
