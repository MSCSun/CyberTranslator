using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarMusicSkillStore : IMusicSkillStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarMusicSkillStore(ISqlSugarClient db) => _db = db;

    public async Task<MusicSkillEntity> CreateAsync(MusicSkillEntity entity)
    {
        await _db.Insertable(entity).ExecuteCommandAsync();
        return entity;
    }

    public Task<MusicSkillEntity?> FindByIdAsync(Guid userId, Guid id) =>
        _db.Queryable<MusicSkillEntity>().FirstAsync(x => x.UserId == userId && x.Id == id);

    public Task<MusicSkillEntity?> FindFirstAsync(Guid userId) =>
        _db.Queryable<MusicSkillEntity>()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.IsSystemDefault)
            .OrderBy(x => x.Name)
            .FirstAsync();

    public async Task<IReadOnlyList<MusicSkillEntity>> ListAsync(Guid userId, string? tagFilter = null)
    {
        var query = _db.Queryable<MusicSkillEntity>().Where(x => x.UserId == userId);
        if (!string.IsNullOrWhiteSpace(tagFilter))
        {
            query = query.Where(x => x.Tags != null && x.Tags.Contains(tagFilter));
        }

        return await query
            .OrderByDescending(x => x.IsSystemDefault)
            .OrderBy(x => x.Name)
            .ToListAsync();
    }

    public Task<bool> UpdateAsync(MusicSkillEntity entity) =>
        _db.Updateable(entity).ExecuteCommandHasChangeAsync();

    public Task<bool> DeleteAsync(Guid userId, Guid id) =>
        _db.Deleteable<MusicSkillEntity>()
            .Where(x => x.UserId == userId && x.Id == id && !x.IsSystemDefault)
            .ExecuteCommandHasChangeAsync();

    public Task<bool> AnyForUserAsync(Guid userId) =>
        _db.Queryable<MusicSkillEntity>().AnyAsync(x => x.UserId == userId);
}

