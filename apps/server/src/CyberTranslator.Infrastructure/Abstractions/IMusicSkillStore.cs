using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface IMusicSkillStore
{
    Task<MusicSkillEntity> CreateAsync(MusicSkillEntity entity);
    Task<MusicSkillEntity?> FindByIdAsync(Guid userId, Guid id);
    Task<MusicSkillEntity?> FindFirstAsync(Guid userId);
    Task<IReadOnlyList<MusicSkillEntity>> ListAsync(Guid userId, string? tagFilter = null);
    Task<bool> UpdateAsync(MusicSkillEntity entity);
    Task<bool> DeleteAsync(Guid userId, Guid id);
    Task<bool> AnyForUserAsync(Guid userId);
}
