namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeCategoryItem(
    Guid Id,
    Guid SpaceId,
    string Name,
    string? Code,
    int Sort,
    bool IsActive,
    int DocumentCount,
    DateTime CreatedAt,
    DateTime? UpdatedAt);
