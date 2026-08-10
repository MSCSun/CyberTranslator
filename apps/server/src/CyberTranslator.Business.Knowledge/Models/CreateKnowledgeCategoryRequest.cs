namespace CyberTranslator.Business.Knowledge.Models;

public sealed record CreateKnowledgeCategoryRequest(string Name, string? Code = null, int? Sort = null);
