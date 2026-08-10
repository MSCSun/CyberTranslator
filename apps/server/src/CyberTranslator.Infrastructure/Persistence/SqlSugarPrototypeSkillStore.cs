using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarPrototypeSkillStore : IPrototypeSkillStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarPrototypeSkillStore(ISqlSugarClient db) => _db = db;

    public async Task<PrototypeSkillEntity> CreateAsync(PrototypeSkillEntity entity)
    {
        await _db.Insertable(entity).ExecuteCommandAsync();
        return entity;
    }

    public Task<PrototypeSkillEntity?> FindByIdAsync(Guid userId, Guid id) =>
        _db.Queryable<PrototypeSkillEntity>().FirstAsync(x => x.UserId == userId && x.Id == id);

    public Task<PrototypeSkillEntity?> FindFirstAsync(Guid userId) =>
        _db.Queryable<PrototypeSkillEntity>()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.IsSystemDefault)
            .OrderBy(x => x.Name)
            .FirstAsync();

    public async Task<IReadOnlyList<PrototypeSkillEntity>> ListAsync(Guid userId, string? tagFilter = null)
    {
        var query = _db.Queryable<PrototypeSkillEntity>().Where(x => x.UserId == userId);
        if (!string.IsNullOrWhiteSpace(tagFilter))
            query = query.Where(x => x.Tags != null && x.Tags.Contains(tagFilter));

        return await query
            .OrderByDescending(x => x.IsSystemDefault)
            .OrderBy(x => x.Name)
            .ToListAsync();
    }

    public Task<bool> UpdateAsync(PrototypeSkillEntity entity) =>
        _db.Updateable(entity).ExecuteCommandHasChangeAsync();

    public Task<bool> DeleteAsync(Guid userId, Guid id) =>
        _db.Deleteable<PrototypeSkillEntity>()
            .Where(x => x.UserId == userId && x.Id == id && !x.IsSystemDefault)
            .ExecuteCommandHasChangeAsync();

    public Task<bool> AnyForUserAsync(Guid userId) =>
        _db.Queryable<PrototypeSkillEntity>().AnyAsync(x => x.UserId == userId);
}

