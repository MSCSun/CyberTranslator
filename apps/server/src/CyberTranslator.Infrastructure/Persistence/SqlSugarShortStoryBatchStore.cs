using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarShortStoryBatchStore : IShortStoryBatchStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarShortStoryBatchStore(ISqlSugarClient db) => _db = db;

    public async Task<ShortStoryBatchRunEntity> CreateRunAsync(ShortStoryBatchRunEntity entity)
    {
        await _db.Insertable(entity)
            .IgnoreColumns(ignoreNullColumn: true)
            .ExecuteCommandAsync();
        return entity;
    }

    public Task<ShortStoryBatchRunEntity?> FindRunAsync(Guid userId, Guid id)
        => _db.Queryable<ShortStoryBatchRunEntity>()
            .FirstAsync(x => x.UserId == userId && x.Id == id);

    public async Task<IReadOnlyList<ShortStoryBatchRunEntity>> ListRunsAsync(Guid userId, int page, int pageSize)
        => await _db.Queryable<ShortStoryBatchRunEntity>()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreatedAt)
            .Skip((Math.Max(page, 1) - 1) * pageSize)
            .Take(Math.Clamp(pageSize, 1, 100))
            .ToListAsync();

    public Task UpdateRunAsync(ShortStoryBatchRunEntity entity)
        => _db.Updateable(entity).ExecuteCommandAsync();

    public async Task AddItemsAsync(IReadOnlyList<ShortStoryBatchItemEntity> items)
    {
        if (items.Count == 0) return;

        // SqlSugar 批量插入不支持 ignoreNullColumn，逐条插入并忽略空列
        foreach (var item in items)
        {
            await _db.Insertable(item)
                .IgnoreColumns(ignoreNullColumn: true)
                .ExecuteCommandAsync();
        }
    }

    public async Task<IReadOnlyList<ShortStoryBatchItemEntity>> ListItemsAsync(Guid batchRunId)
        => await _db.Queryable<ShortStoryBatchItemEntity>()
            .Where(x => x.BatchRunId == batchRunId)
            .OrderBy(x => x.SortOrder)
            .ToListAsync();

    public Task<ShortStoryBatchItemEntity?> FindItemAsync(Guid userId, Guid itemId)
        => _db.Queryable<ShortStoryBatchItemEntity>()
            .FirstAsync(x => x.UserId == userId && x.Id == itemId);

    public Task UpdateItemAsync(ShortStoryBatchItemEntity entity)
        => _db.Updateable(entity).ExecuteCommandAsync();

    public async Task<IReadOnlyList<ShortStoryBatchItemEntity>> ListPendingItemsAsync(int take)
    {
        var runs = await _db.Queryable<ShortStoryBatchRunEntity>()
            .Where(x => x.Status == 1)
            .ToListAsync();
        if (runs.Count == 0) return [];

        var result = new List<ShortStoryBatchItemEntity>();
        foreach (var run in runs)
        {
            var active = await CountActiveItemsAsync(run.Id);
            if (active >= run.Concurrency) continue;

            var slots = run.Concurrency - active;
            var items = await _db.Queryable<ShortStoryBatchItemEntity>()
                .Where(x => x.BatchRunId == run.Id && x.Status == 0)
                .OrderBy(x => x.SortOrder)
                .Take(slots)
                .ToListAsync();
            result.AddRange(items);
        }

        return result.Take(take).ToList();
    }

    public async Task<IReadOnlyList<ShortStoryBatchRunEntity>> ListRunningRunsAsync()
        => await _db.Queryable<ShortStoryBatchRunEntity>().Where(x => x.Status == 1).ToListAsync();

    public Task<int> CountItemsByStatusAsync(Guid batchRunId, int status)
        => _db.Queryable<ShortStoryBatchItemEntity>()
            .Where(x => x.BatchRunId == batchRunId && x.Status == status)
            .CountAsync();

    public Task<int> CountActiveItemsAsync(Guid batchRunId)
        => _db.Queryable<ShortStoryBatchItemEntity>()
            .Where(x => x.BatchRunId == batchRunId && (x.Status == 1 || x.Status == 2 || x.Status == 3))
            .CountAsync();
}

