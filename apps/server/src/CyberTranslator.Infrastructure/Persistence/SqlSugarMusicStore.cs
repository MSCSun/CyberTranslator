using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Infrastructure.Abstractions;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarMusicStore : IMusicStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarMusicStore(ISqlSugarClient db)
    {
        _db = db;
    }

    public async Task<MusicProjectEntity> CreateProjectAsync(MusicProjectEntity project)
    {
        await _db.Insertable(project).ExecuteCommandAsync();
        return project;
    }

    public Task<MusicProjectEntity?> FindProjectAsync(Guid userId, Guid projectId) =>
        _db.Queryable<MusicProjectEntity>()
            .FirstAsync(x => x.UserId == userId && x.Id == projectId);

    public async Task<IReadOnlyList<MusicProjectEntity>> ListProjectsAsync(Guid userId, int page, int pageSize)
    {
        return await _db.Queryable<MusicProjectEntity>()
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.UpdatedAt ?? x.CreatedAt, OrderByType.Desc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
    }

    public Task<int> CountProjectsAsync(Guid userId) =>
        _db.Queryable<MusicProjectEntity>().Where(x => x.UserId == userId).CountAsync();

    public async Task<bool> UpdateProjectAsync(MusicProjectEntity project)
    {
        var rows = await _db.Updateable(project).WhereColumns(x => x.Id).ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<bool> DeleteProjectAsync(Guid userId, Guid projectId)
    {
        await _db.Deleteable<MusicTrackEntity>().Where(x => x.ProjectId == projectId).ExecuteCommandAsync();
        var rows = await _db.Deleteable<MusicProjectEntity>()
            .Where(x => x.UserId == userId && x.Id == projectId)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<MusicTrackEntity> CreateTrackAsync(MusicTrackEntity track)
    {
        await _db.Insertable(track).ExecuteCommandAsync();
        return track;
    }

    public Task<MusicTrackEntity?> FindTrackAsync(Guid projectId, Guid trackId) =>
        _db.Queryable<MusicTrackEntity>()
            .FirstAsync(x => x.ProjectId == projectId && x.Id == trackId);

    public async Task<IReadOnlyList<MusicTrackEntity>> ListTracksAsync(Guid projectId)
    {
        return await _db.Queryable<MusicTrackEntity>()
            .Where(x => x.ProjectId == projectId)
            .OrderBy(x => x.SortOrder)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync();
    }

    public async Task<bool> UpdateTrackAsync(MusicTrackEntity track)
    {
        var rows = await _db.Updateable(track).WhereColumns(x => x.Id).ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<bool> DeleteTrackAsync(Guid projectId, Guid trackId)
    {
        var rows = await _db.Deleteable<MusicTrackEntity>()
            .Where(x => x.ProjectId == projectId && x.Id == trackId)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<MusicGenerationJobEntity> CreateJobAsync(MusicGenerationJobEntity job)
    {
        await _db.Insertable(job).ExecuteCommandAsync();
        return job;
    }

    public Task<MusicGenerationJobEntity?> FindJobAsync(Guid userId, Guid jobId) =>
        _db.Queryable<MusicGenerationJobEntity>()
            .FirstAsync(x => x.UserId == userId && x.Id == jobId);

    public Task<MusicGenerationJobEntity?> FindActiveJobForTrackAsync(Guid trackId) =>
        _db.Queryable<MusicGenerationJobEntity>()
            .Where(x => x.TrackId == trackId && (x.Status == 0 || x.Status == 1))
            .OrderBy(x => x.CreatedAt, OrderByType.Desc)
            .FirstAsync();

    public Task<MusicGenerationJobEntity?> FindLatestCompletedJobForTrackAsync(Guid trackId, string? providerName = null) =>
        _db.Queryable<MusicGenerationJobEntity>()
            .Where(x => x.TrackId == trackId && x.Status == 2)
            .WhereIF(!string.IsNullOrWhiteSpace(providerName), x => x.ProviderName == providerName)
            .OrderBy(x => x.CompletedAt ?? x.CreatedAt, OrderByType.Desc)
            .FirstAsync();

    public async Task<IReadOnlyList<MusicGenerationJobEntity>> ListPendingJobsAsync(int limit)
    {
        return await _db.Queryable<MusicGenerationJobEntity>()
            .Where(x => x.Status == 0 || x.Status == 1)
            .OrderBy(x => x.CreatedAt)
            .Take(limit)
            .ToListAsync();
    }

    public async Task<bool> UpdateJobAsync(MusicGenerationJobEntity job)
    {
        var rows = await _db.Updateable(job).WhereColumns(x => x.Id).ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<IReadOnlyList<MusicProviderEntity>> ListProvidersAsync(Guid userId)
    {
        return await _db.Queryable<MusicProviderEntity>()
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.Priority, OrderByType.Desc)
            .ToListAsync();
    }

    public Task<MusicProviderEntity?> FindProviderAsync(Guid userId, Guid providerId) =>
        _db.Queryable<MusicProviderEntity>()
            .FirstAsync(x => x.UserId == userId && x.Id == providerId);

    public Task<MusicProviderEntity?> GetActiveProviderAsync(Guid userId, string? providerName)
    {
        var query = _db.Queryable<MusicProviderEntity>()
            .Where(x => x.UserId == userId && x.IsEnabled);
        if (!string.IsNullOrWhiteSpace(providerName))
        {
            query = query.Where(x => x.ProviderName == providerName);
        }

        return query.OrderBy(x => x.Priority, OrderByType.Desc).FirstAsync();
    }

    public async Task<MusicProviderEntity> UpsertProviderAsync(MusicProviderEntity provider)
    {
        var existing = await _db.Queryable<MusicProviderEntity>()
            .FirstAsync(x => x.UserId == provider.UserId && x.Id == provider.Id);
        if (existing is null)
        {
            await _db.Insertable(provider).ExecuteCommandAsync();
        }
        else
        {
            await _db.Updateable(provider).WhereColumns(x => x.Id).ExecuteCommandAsync();
        }

        return provider;
    }

    public async Task<bool> DeleteProviderAsync(Guid userId, Guid providerId)
    {
        var rows = await _db.Deleteable<MusicProviderEntity>()
            .Where(x => x.UserId == userId && x.Id == providerId)
            .ExecuteCommandAsync();
        return rows > 0;
    }
}

