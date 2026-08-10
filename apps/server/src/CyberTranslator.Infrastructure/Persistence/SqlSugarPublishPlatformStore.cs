using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarPublishPlatformStore : IPublishPlatformStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarPublishPlatformStore(ISqlSugarClient db) => _db = db;

    public async Task UpsertCredentialAsync(PublishPlatformCredentialEntity entity)
    {
        var existing = await GetCredentialAsync(entity.UserId, entity.Platform);
        if (existing is null) await _db.Insertable(entity).ExecuteCommandAsync();
        else await _db.Updateable(entity).ExecuteCommandAsync();
    }

    public Task<PublishPlatformCredentialEntity?> GetCredentialAsync(Guid userId, string platform)
        => _db.Queryable<PublishPlatformCredentialEntity>()
            .FirstAsync(x => x.UserId == userId && x.Platform == platform);

    public async Task UpsertBindingAsync(PublishPlatformBindingEntity entity)
    {
        var existing = await GetBindingAsync(entity.UserId, entity.NovelId, entity.Platform);
        if (existing is null) await _db.Insertable(entity).ExecuteCommandAsync();
        else
        {
            entity.Id = existing.Id;
            entity.CreatedAt = existing.CreatedAt;
            await _db.Updateable(entity).ExecuteCommandAsync();
        }
    }

    public Task<PublishPlatformBindingEntity?> GetBindingAsync(Guid userId, Guid novelId, string platform)
        => _db.Queryable<PublishPlatformBindingEntity>()
            .FirstAsync(x => x.UserId == userId && x.NovelId == novelId && x.Platform == platform);

    public Task AddTaskAsync(PublishPlatformTaskEntity entity)
        => _db.Insertable(entity).ExecuteCommandAsync();

    public Task UpdateTaskAsync(PublishPlatformTaskEntity entity)
        => _db.Updateable(entity).ExecuteCommandAsync();

    public Task<PublishPlatformTaskEntity?> GetTaskAsync(Guid userId, Guid taskId)
        => _db.Queryable<PublishPlatformTaskEntity>()
            .FirstAsync(x => x.UserId == userId && x.Id == taskId);

    public async Task<IReadOnlyList<PublishPlatformTaskEntity>> ListTasksByNovelAsync(
        Guid userId, Guid novelId, string? platform = null)
    {
        var query = _db.Queryable<PublishPlatformTaskEntity>()
            .Where(x => x.UserId == userId && x.NovelId == novelId);
        if (!string.IsNullOrWhiteSpace(platform))
            query = query.Where(x => x.Platform == platform);
        return await query.OrderByDescending(x => x.CreatedAt).ToListAsync();
    }

    public async Task<IReadOnlyList<PublishPlatformTaskEntity>> ListDueTasksAsync(DateTime utcNow, int take = 20)
        => await _db.Queryable<PublishPlatformTaskEntity>()
            .Where(x => x.Status == 0 && x.ScheduledUploadAt <= utcNow)
            .OrderBy(x => x.ScheduledUploadAt)
            .Take(take)
            .ToListAsync();

    public Task<bool> HasActiveTaskAsync(Guid userId, Guid novelId, string platform, Guid chapterId)
        => _db.Queryable<PublishPlatformTaskEntity>()
            .AnyAsync(x => x.UserId == userId && x.NovelId == novelId && x.Platform == platform
                && x.ChapterId == chapterId && (x.Status == 0 || x.Status == 1));
}

