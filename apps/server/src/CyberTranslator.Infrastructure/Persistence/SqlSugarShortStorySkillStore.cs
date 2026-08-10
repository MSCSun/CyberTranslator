using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarShortStorySkillStore : IShortStorySkillStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarShortStorySkillStore(ISqlSugarClient db) => _db = db;

    public async Task<ShortStorySkillEntity> CreateAsync(ShortStorySkillEntity entity)
    {
        await _db.Insertable(entity).ExecuteCommandAsync();
        return entity;
    }

    public async Task<ShortStorySkillEntity?> FindByIdAsync(Guid userId, Guid id)
    {
        return await _db.Queryable<ShortStorySkillEntity>()
            .FirstAsync(x => x.UserId == userId && x.Id == id);
    }

    public async Task<IReadOnlyList<ShortStorySkillEntity>> ListAsync(Guid userId, string? tagFilter = null)
    {
        var query = _db.Queryable<ShortStorySkillEntity>()
            .Where(x => x.UserId == userId);
        if (!string.IsNullOrWhiteSpace(tagFilter))
        {
            query = query.Where(x => x.Tags != null && x.Tags.Contains(tagFilter));
        }

        return await query
            .OrderByDescending(x => x.IsSystemDefault)
            .OrderBy(x => x.Name)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<ShortStorySkillEntity>> ListByIdsAsync(Guid userId, IReadOnlyList<Guid> ids)
    {
        if (ids.Count == 0) return [];
        return await _db.Queryable<ShortStorySkillEntity>()
            .Where(x => x.UserId == userId && ids.Contains(x.Id))
            .ToListAsync();
    }

    public async Task<bool> UpdateAsync(ShortStorySkillEntity entity)
    {
        return await _db.Updateable(entity).ExecuteCommandHasChangeAsync();
    }

    public async Task<bool> DeleteAsync(Guid userId, Guid id)
    {
        return await _db.Deleteable<ShortStorySkillEntity>()
            .Where(x => x.UserId == userId && x.Id == id && !x.IsSystemDefault)
            .ExecuteCommandHasChangeAsync();
    }

    public async Task<bool> AnyForUserAsync(Guid userId)
    {
        return await _db.Queryable<ShortStorySkillEntity>()
            .AnyAsync(x => x.UserId == userId);
    }
}

