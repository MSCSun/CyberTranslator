using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarDramaSkillStore : IDramaSkillStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarDramaSkillStore(ISqlSugarClient db) => _db = db;

    public async Task<DramaSkillEntity> CreateAsync(DramaSkillEntity entity)
    {
        await _db.Insertable(entity).ExecuteCommandAsync();
        return entity;
    }

    public Task<DramaSkillEntity?> FindByIdAsync(Guid userId, Guid id) =>
        _db.Queryable<DramaSkillEntity>().FirstAsync(x => x.UserId == userId && x.Id == id);

    public Task<DramaSkillEntity?> FindFirstAsync(Guid userId) =>
        _db.Queryable<DramaSkillEntity>()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.IsSystemDefault)
            .OrderBy(x => x.Name)
            .FirstAsync();

    public async Task<IReadOnlyList<DramaSkillEntity>> ListAsync(Guid userId, string? tagFilter = null)
    {
        var query = _db.Queryable<DramaSkillEntity>().Where(x => x.UserId == userId);
        if (!string.IsNullOrWhiteSpace(tagFilter))
        {
            query = query.Where(x => x.Tags != null && x.Tags.Contains(tagFilter));
        }

        return await query
            .OrderByDescending(x => x.IsSystemDefault)
            .OrderBy(x => x.Name)
            .ToListAsync();
    }

    public Task<bool> UpdateAsync(DramaSkillEntity entity) =>
        _db.Updateable(entity).ExecuteCommandHasChangeAsync();

    public Task<bool> DeleteAsync(Guid userId, Guid id) =>
        _db.Deleteable<DramaSkillEntity>()
            .Where(x => x.UserId == userId && x.Id == id && !x.IsSystemDefault)
            .ExecuteCommandHasChangeAsync();

    public Task<bool> AnyForUserAsync(Guid userId) =>
        _db.Queryable<DramaSkillEntity>().AnyAsync(x => x.UserId == userId);
}

