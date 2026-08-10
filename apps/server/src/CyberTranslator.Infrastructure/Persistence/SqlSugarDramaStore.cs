using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Infrastructure.Abstractions;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarDramaStore : IDramaStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarDramaStore(ISqlSugarClient db) => _db = db;

    public async Task<DramaProjectEntity> CreateProjectAsync(DramaProjectEntity project)
    {
        await _db.Insertable(project).ExecuteCommandAsync();
        return project;
    }

    public Task<DramaProjectEntity?> FindProjectAsync(Guid userId, Guid projectId) =>
        _db.Queryable<DramaProjectEntity>().FirstAsync(x => x.UserId == userId && x.Id == projectId);

    public async Task<IReadOnlyList<DramaProjectEntity>> ListProjectsAsync(Guid userId, int page, int pageSize)
    {
        return await _db.Queryable<DramaProjectEntity>()
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.UpdatedAt ?? x.CreatedAt, OrderByType.Desc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
    }

    public async Task<bool> UpdateProjectAsync(DramaProjectEntity project)
    {
        var rows = await _db.Updateable(project).WhereColumns(x => x.Id).ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<bool> DeleteProjectAsync(Guid userId, Guid projectId)
    {
        var episodeIds = await _db.Queryable<DramaEpisodeEntity>()
            .Where(x => x.ProjectId == projectId)
            .Select(x => x.Id)
            .ToListAsync();
        if (episodeIds.Count > 0)
        {
            await _db.Deleteable<DramaShotEntity>().Where(x => episodeIds.Contains(x.EpisodeId)).ExecuteCommandAsync();
            await _db.Deleteable<DramaGenerationJobEntity>().Where(x => x.ProjectId == projectId).ExecuteCommandAsync();
            await _db.Deleteable<DramaEpisodeEntity>().Where(x => x.ProjectId == projectId).ExecuteCommandAsync();
        }

        var rows = await _db.Deleteable<DramaProjectEntity>()
            .Where(x => x.UserId == userId && x.Id == projectId)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<DramaEpisodeEntity> CreateEpisodeAsync(DramaEpisodeEntity episode)
    {
        await _db.Insertable(episode).ExecuteCommandAsync();
        return episode;
    }

    public Task<DramaEpisodeEntity?> FindEpisodeAsync(Guid projectId, Guid episodeId) =>
        _db.Queryable<DramaEpisodeEntity>().FirstAsync(x => x.ProjectId == projectId && x.Id == episodeId);

    public async Task<IReadOnlyList<DramaEpisodeEntity>> ListEpisodesAsync(Guid projectId)
    {
        return await _db.Queryable<DramaEpisodeEntity>()
            .Where(x => x.ProjectId == projectId)
            .OrderBy(x => x.SortOrder)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync();
    }

    public async Task<bool> UpdateEpisodeAsync(DramaEpisodeEntity episode)
    {
        var rows = await _db.Updateable(episode).WhereColumns(x => x.Id).ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<bool> DeleteEpisodeAsync(Guid projectId, Guid episodeId)
    {
        await _db.Deleteable<DramaShotEntity>().Where(x => x.EpisodeId == episodeId).ExecuteCommandAsync();
        await _db.Deleteable<DramaGenerationJobEntity>().Where(x => x.EpisodeId == episodeId).ExecuteCommandAsync();
        var rows = await _db.Deleteable<DramaEpisodeEntity>()
            .Where(x => x.ProjectId == projectId && x.Id == episodeId)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<IReadOnlyList<DramaShotEntity>> ListShotsAsync(Guid episodeId)
    {
        return await _db.Queryable<DramaShotEntity>()
            .Where(x => x.EpisodeId == episodeId)
            .OrderBy(x => x.ShotIndex)
            .ToListAsync();
    }

    public async Task UpsertShotsAsync(IReadOnlyList<DramaShotEntity> shots)
    {
        if (shots.Count == 0) return;
        foreach (var shot in shots)
        {
            var existing = await _db.Queryable<DramaShotEntity>()
                .FirstAsync(x => x.EpisodeId == shot.EpisodeId && x.ShotIndex == shot.ShotIndex);
            if (existing is null)
            {
                await _db.Insertable(shot).ExecuteCommandAsync();
            }
            else
            {
                shot.Id = existing.Id;
                await _db.Updateable(shot).WhereColumns(x => x.Id).ExecuteCommandAsync();
            }
        }
    }

    public Task DeleteShotsAsync(Guid episodeId) =>
        _db.Deleteable<DramaShotEntity>().Where(x => x.EpisodeId == episodeId).ExecuteCommandAsync();

    public async Task<DramaGenerationJobEntity> CreateJobAsync(DramaGenerationJobEntity job)
    {
        await _db.Insertable(job).ExecuteCommandAsync();
        return job;
    }

    public Task<DramaGenerationJobEntity?> FindJobAsync(Guid userId, Guid jobId) =>
        _db.Queryable<DramaGenerationJobEntity>().FirstAsync(x => x.UserId == userId && x.Id == jobId);

    public Task<DramaGenerationJobEntity?> FindActiveJobForEpisodeAsync(Guid episodeId) =>
        _db.Queryable<DramaGenerationJobEntity>()
            .Where(x => x.EpisodeId == episodeId && (x.Status == 0 || x.Status == 1))
            .OrderBy(x => x.CreatedAt, OrderByType.Desc)
            .FirstAsync();

    public async Task<IReadOnlyList<DramaGenerationJobEntity>> ListPendingJobsAsync(int limit)
    {
        return await _db.Queryable<DramaGenerationJobEntity>()
            .Where(x => x.Status == 0 || x.Status == 1)
            .OrderBy(x => x.CreatedAt)
            .Take(limit)
            .ToListAsync();
    }

    public async Task<bool> UpdateJobAsync(DramaGenerationJobEntity job)
    {
        var rows = await _db.Updateable(job).WhereColumns(x => x.Id).ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<IReadOnlyList<DramaProviderEntity>> ListProvidersAsync(Guid userId)
    {
        return await _db.Queryable<DramaProviderEntity>()
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.Priority, OrderByType.Desc)
            .ToListAsync();
    }

    public Task<DramaProviderEntity?> FindProviderAsync(Guid userId, Guid providerId) =>
        _db.Queryable<DramaProviderEntity>().FirstAsync(x => x.UserId == userId && x.Id == providerId);

    public Task<DramaProviderEntity?> GetActiveProviderAsync(Guid userId, string? providerName, string? purpose = null)
    {
        var query = _db.Queryable<DramaProviderEntity>().Where(x => x.UserId == userId && x.IsEnabled);
        if (!string.IsNullOrWhiteSpace(providerName))
        {
            query = query.Where(x => x.ProviderName == providerName);
        }

        if (!string.IsNullOrWhiteSpace(purpose))
        {
            var normalized = DramaProviderPurpose.Normalize(purpose);
            // 旧数据 Purpose 可能为空，按 Image 兼容
            if (normalized == DramaProviderPurpose.Image)
            {
                query = query.Where(x =>
                    x.Purpose == normalized
                    || x.Purpose == ""
                    || x.Purpose == null!);
            }
            else
            {
                query = query.Where(x => x.Purpose == normalized);
            }
        }

        return query.OrderBy(x => x.Priority, OrderByType.Desc).FirstAsync();
    }

    public async Task<DramaProviderEntity> UpsertProviderAsync(DramaProviderEntity provider)
    {
        var existing = await _db.Queryable<DramaProviderEntity>()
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
        var rows = await _db.Deleteable<DramaProviderEntity>()
            .Where(x => x.UserId == userId && x.Id == providerId)
            .ExecuteCommandAsync();
        return rows > 0;
    }
}

