using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Infrastructure.Abstractions;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarFanqieStore : IFanqieStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarFanqieStore(ISqlSugarClient db) => _db = db;

    public async Task<FanqieCredentialEntity?> GetCredentialAsync(Guid userId)
    {
        var items = await _db.Queryable<FanqieCredentialEntity>()
            .Where(x => x.UserId == userId)
            .Take(1)
            .ToListAsync();
        return items.FirstOrDefault();
    }

    public async Task UpsertCredentialAsync(FanqieCredentialEntity entity)
    {
        var existing = await GetCredentialAsync(entity.UserId);
        if (existing is null) await _db.Insertable(entity).ExecuteCommandAsync();
        else await _db.Updateable(entity).ExecuteCommandAsync();
    }

    public async Task<FanqieBookBindingEntity?> GetBindingByNovelIdAsync(Guid userId, Guid novelId)
    {
        var items = await _db.Queryable<FanqieBookBindingEntity>()
            .Where(x => x.UserId == userId && x.NovelId == novelId)
            .Take(1)
            .ToListAsync();
        return items.FirstOrDefault();
    }

    public async Task UpsertBindingAsync(FanqieBookBindingEntity entity)
    {
        var items = await _db.Queryable<FanqieBookBindingEntity>()
            .Where(x => x.Id == entity.Id)
            .Take(1)
            .ToListAsync();
        var existing = items.FirstOrDefault();
        if (existing is null) await _db.Insertable(entity).ExecuteCommandAsync();
        else await _db.Updateable(entity).ExecuteCommandAsync();
    }

    public async Task<IReadOnlyList<FanqiePublishTaskEntity>> ListTasksByNovelIdAsync(Guid userId, Guid novelId, int limit = 100)
        => await _db.Queryable<FanqiePublishTaskEntity>()
            .Where(x => x.UserId == userId && x.NovelId == novelId)
            .OrderByDescending(x => x.CreatedAt)
            .Take(limit)
            .ToListAsync();

    public async Task<FanqiePublishTaskEntity?> GetTaskAsync(Guid userId, Guid taskId)
    {
        var items = await _db.Queryable<FanqiePublishTaskEntity>()
            .Where(x => x.UserId == userId && x.Id == taskId)
            .Take(1)
            .ToListAsync();
        return items.FirstOrDefault();
    }

    public Task AddTaskAsync(FanqiePublishTaskEntity entity)
        => _db.Insertable(entity).ExecuteCommandAsync();

    public Task UpdateTaskAsync(FanqiePublishTaskEntity entity)
        => _db.Updateable(entity).ExecuteCommandAsync();

    public async Task<IReadOnlyList<FanqiePublishTaskEntity>> ListDueTasksAsync(DateTime utcNow, int limit = 20)
        => await _db.Queryable<FanqiePublishTaskEntity>()
            .Where(x => x.Status == 0 && x.ScheduledUploadAt <= utcNow)
            .OrderBy(x => x.ScheduledUploadAt)
            .Take(limit)
            .ToListAsync();

    public async Task<bool> HasSuccessfulTaskAsync(Guid userId, Guid novelId, Guid chapterId)
        => await _db.Queryable<FanqiePublishTaskEntity>()
            .AnyAsync(x => x.UserId == userId && x.NovelId == novelId && x.ChapterId == chapterId && x.Status == 2);

    public async Task<bool> HasActiveTaskAsync(Guid userId, Guid novelId, Guid chapterId)
        => await _db.Queryable<FanqiePublishTaskEntity>()
            .AnyAsync(x => x.UserId == userId && x.NovelId == novelId && x.ChapterId == chapterId && (x.Status == 0 || x.Status == 1));
}

