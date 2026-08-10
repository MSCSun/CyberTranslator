using CyberTranslator.Core.Llm;
using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

/// <summary>
/// 模型供应商配置存储（SqlSugar 实现）。
/// </summary>
public sealed class SqlSugarModelProviderStore : IModelProviderStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarModelProviderStore(ISqlSugarClient db)
    {
        _db = db;
    }

    public async Task<List<ModelProviderEntity>> GetByUserAsync(Guid userId, string? purpose, CancellationToken ct)
    {
        var normalizedPurpose = string.IsNullOrWhiteSpace(purpose) ? null : ModelPurpose.Normalize(purpose);
        return await _db.Queryable<ModelProviderEntity>()
            .Where(x => x.UserId == userId)
            .WhereIF(normalizedPurpose is not null, x => x.Purpose == normalizedPurpose)
            .OrderBy(x => x.Purpose)
            .OrderBy(x => x.Priority, OrderByType.Desc)
            .ToListAsync(ct);
    }

    public async Task<ModelProviderEntity?> GetActiveAsync(Guid userId, string purpose, CancellationToken ct)
    {
        var normalizedPurpose = ModelPurpose.Normalize(purpose);
        var items = await _db.Queryable<ModelProviderEntity>()
            .Where(x => x.UserId == userId && x.IsEnabled && x.Purpose == normalizedPurpose)
            .OrderBy(x => x.Priority, OrderByType.Desc)
            .Take(1)
            .ToListAsync(ct);
        return items.FirstOrDefault();
    }

    public async Task<ModelProviderEntity?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var items = await _db.Queryable<ModelProviderEntity>()
            .Where(x => x.Id == id)
            .Take(1)
            .ToListAsync(ct);
        return items.FirstOrDefault();
    }

    public async Task<ModelProviderEntity> CreateAsync(ModelProviderEntity entity, CancellationToken ct)
    {
        entity.Id = Guid.NewGuid();
        entity.CreatedAt = DateTime.UtcNow;
        await _db.Insertable(entity).ExecuteCommandAsync(ct);
        return entity;
    }

    public async Task<ModelProviderEntity> UpdateAsync(ModelProviderEntity entity, CancellationToken ct)
    {
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(entity)
            .WhereColumns(x => x.Id)
            .ExecuteCommandAsync(ct);
        return entity;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct)
    {
        var rows = await _db.Deleteable<ModelProviderEntity>()
            .Where(x => x.Id == id)
            .ExecuteCommandAsync(ct);
        return rows > 0;
    }

    public async Task CreateLogAsync(ModelRequestLogEntity log, CancellationToken ct)
    {
        log.Id = Guid.NewGuid();
        log.CreatedAt = DateTime.UtcNow;
        await _db.Insertable(log).ExecuteCommandAsync(ct);
    }

    public async Task<IReadOnlyList<ModelDailyUsageRow>> GetDailyUsageAsync(
        Guid userId, DateOnly startDate, DateOnly endDate, string? purpose, CancellationToken ct)
    {
        var rangeStart = startDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var rangeEnd = endDate.ToDateTime(new TimeOnly(23, 59, 59), DateTimeKind.Utc);

        var query = _db.Queryable<ModelRequestLogEntity>()
            .Where(x => x.UserId == userId && x.CreatedAt >= rangeStart && x.CreatedAt <= rangeEnd);
        if (!string.IsNullOrWhiteSpace(purpose))
            query = query.Where(x => x.Purpose == purpose);

        var rows = await query.ToListAsync(ct);
        return rows
            .GroupBy(x => DateOnly.FromDateTime(x.CreatedAt.Date))
            .Select(g => new ModelDailyUsageRow(
                g.Key,
                g.Count(),
                g.Sum(x => x.TokensIn),
                g.Sum(x => x.TokensOut),
                g.Count(x => x.Success),
                g.Count(x => !x.Success)))
            .OrderBy(x => x.Date)
            .ToList();
    }

    public async Task<IReadOnlyList<ModelPurposeUsageRow>> GetPurposeUsageAsync(
        Guid userId, DateOnly startDate, DateOnly endDate, CancellationToken ct)
    {
        var rangeStart = startDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var rangeEnd = endDate.ToDateTime(new TimeOnly(23, 59, 59), DateTimeKind.Utc);

        var rows = await _db.Queryable<ModelRequestLogEntity>()
            .Where(x => x.UserId == userId && x.CreatedAt >= rangeStart && x.CreatedAt <= rangeEnd)
            .ToListAsync(ct);

        return rows
            .GroupBy(x => string.IsNullOrWhiteSpace(x.Purpose) ? "Unknown" : x.Purpose!)
            .Select(g => new ModelPurposeUsageRow(
                g.Key,
                g.Count(),
                g.Sum(x => x.TokensIn),
                g.Sum(x => x.TokensOut)))
            .OrderByDescending(x => x.RequestCount)
            .ToList();
    }
}

