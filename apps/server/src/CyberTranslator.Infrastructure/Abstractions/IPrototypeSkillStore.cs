using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface IPrototypeSkillStore
{
    Task<PrototypeSkillEntity> CreateAsync(PrototypeSkillEntity entity);
    Task<PrototypeSkillEntity?> FindByIdAsync(Guid userId, Guid id);
    Task<PrototypeSkillEntity?> FindFirstAsync(Guid userId);
    Task<IReadOnlyList<PrototypeSkillEntity>> ListAsync(Guid userId, string? tagFilter = null);
    Task<bool> UpdateAsync(PrototypeSkillEntity entity);
    Task<bool> DeleteAsync(Guid userId, Guid id);
    Task<bool> AnyForUserAsync(Guid userId);
}
