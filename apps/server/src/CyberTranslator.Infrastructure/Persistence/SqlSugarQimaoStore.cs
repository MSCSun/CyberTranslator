using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Infrastructure.Abstractions;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarQimaoStore : IQimaoStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarQimaoStore(ISqlSugarClient db) => _db = db;

    public async Task<QimaoCredentialEntity?> GetCredentialAsync(Guid userId)
    {
        var items = await _db.Queryable<QimaoCredentialEntity>()
            .Where(x => x.UserId == userId)
            .Take(1)
            .ToListAsync();
        return items.FirstOrDefault();
    }

    public async Task UpsertCredentialAsync(QimaoCredentialEntity entity)
    {
        var existing = await GetCredentialAsync(entity.UserId);
        if (existing is null) await _db.Insertable(entity).ExecuteCommandAsync();
        else await _db.Updateable(entity).ExecuteCommandAsync();
    }

    public async Task<QimaoBookBindingEntity?> GetBindingByNovelIdAsync(Guid userId, Guid novelId)
    {
        var items = await _db.Queryable<QimaoBookBindingEntity>()
            .Where(x => x.UserId == userId && x.NovelId == novelId)
            .Take(1)
            .ToListAsync();
        return items.FirstOrDefault();
    }

    public async Task UpsertBindingAsync(QimaoBookBindingEntity entity)
    {
        var items = await _db.Queryable<QimaoBookBindingEntity>()
            .Where(x => x.Id == entity.Id)
            .Take(1)
            .ToListAsync();
        var existing = items.FirstOrDefault();
        if (existing is null) await _db.Insertable(entity).ExecuteCommandAsync();
        else await _db.Updateable(entity).ExecuteCommandAsync();
    }

    public async Task<IReadOnlyList<QimaoPublishTaskEntity>> ListTasksByNovelIdAsync(Guid userId, Guid novelId, int limit = 100)
        => await _db.Queryable<QimaoPublishTaskEntity>()
            .Where(x => x.UserId == userId && x.NovelId == novelId)
            .OrderByDescending(x => x.CreatedAt)
            .Take(limit)
            .ToListAsync();

    public async Task<QimaoPublishTaskEntity?> GetTaskAsync(Guid userId, Guid taskId)
    {
        var items = await _db.Queryable<QimaoPublishTaskEntity>()
            .Where(x => x.UserId == userId && x.Id == taskId)
            .Take(1)
            .ToListAsync();
        return items.FirstOrDefault();
    }

    public Task AddTaskAsync(QimaoPublishTaskEntity entity)
        => _db.Insertable(entity).ExecuteCommandAsync();

    public Task UpdateTaskAsync(QimaoPublishTaskEntity entity)
        => _db.Updateable(entity).ExecuteCommandAsync();

    public async Task<IReadOnlyList<QimaoPublishTaskEntity>> ListDueTasksAsync(DateTime utcNow, int limit = 20)
        => await _db.Queryable<QimaoPublishTaskEntity>()
            .Where(x => x.Status == 0 && x.ScheduledUploadAt <= utcNow)
            .OrderBy(x => x.ScheduledUploadAt)
            .Take(limit)
            .ToListAsync();

    public async Task<bool> HasSuccessfulTaskAsync(Guid userId, Guid novelId, Guid chapterId)
        => await _db.Queryable<QimaoPublishTaskEntity>()
            .AnyAsync(x => x.UserId == userId && x.NovelId == novelId && x.ChapterId == chapterId && x.Status == 2);

    public async Task<bool> HasActiveTaskAsync(Guid userId, Guid novelId, Guid chapterId)
        => await _db.Queryable<QimaoPublishTaskEntity>()
            .AnyAsync(x => x.UserId == userId && x.NovelId == novelId && x.ChapterId == chapterId && (x.Status == 0 || x.Status == 1));
}

