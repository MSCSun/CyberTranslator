using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface IDramaSkillStore
{
    Task<DramaSkillEntity> CreateAsync(DramaSkillEntity entity);
    Task<DramaSkillEntity?> FindByIdAsync(Guid userId, Guid id);
    Task<DramaSkillEntity?> FindFirstAsync(Guid userId);
    Task<IReadOnlyList<DramaSkillEntity>> ListAsync(Guid userId, string? tagFilter = null);
    Task<bool> UpdateAsync(DramaSkillEntity entity);
    Task<bool> DeleteAsync(Guid userId, Guid id);
    Task<bool> AnyForUserAsync(Guid userId);
}
