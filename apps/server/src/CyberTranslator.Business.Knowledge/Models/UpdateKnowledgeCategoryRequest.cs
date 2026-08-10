namespace CyberTranslator.Business.Knowledge.Models;

public sealed record UpdateKnowledgeCategoryRequest(
    string? Name = null,
    string? Code = null,
    int? Sort = null,
    bool? IsActive = null);
