using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface IShortStorySkillStore
{
    Task<ShortStorySkillEntity> CreateAsync(ShortStorySkillEntity entity);
    Task<ShortStorySkillEntity?> FindByIdAsync(Guid userId, Guid id);
    Task<IReadOnlyList<ShortStorySkillEntity>> ListAsync(Guid userId, string? tagFilter = null);
    Task<IReadOnlyList<ShortStorySkillEntity>> ListByIdsAsync(Guid userId, IReadOnlyList<Guid> ids);
    Task<bool> UpdateAsync(ShortStorySkillEntity entity);
    Task<bool> DeleteAsync(Guid userId, Guid id);
    Task<bool> AnyForUserAsync(Guid userId);
}
