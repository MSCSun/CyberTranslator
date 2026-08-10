using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface IDramaStore
{
    Task<DramaProjectEntity> CreateProjectAsync(DramaProjectEntity project);
    Task<DramaProjectEntity?> FindProjectAsync(Guid userId, Guid projectId);
    Task<IReadOnlyList<DramaProjectEntity>> ListProjectsAsync(Guid userId, int page, int pageSize);
    Task<bool> UpdateProjectAsync(DramaProjectEntity project);
    Task<bool> DeleteProjectAsync(Guid userId, Guid projectId);

    Task<DramaEpisodeEntity> CreateEpisodeAsync(DramaEpisodeEntity episode);
    Task<DramaEpisodeEntity?> FindEpisodeAsync(Guid projectId, Guid episodeId);
    Task<IReadOnlyList<DramaEpisodeEntity>> ListEpisodesAsync(Guid projectId);
    Task<bool> UpdateEpisodeAsync(DramaEpisodeEntity episode);
    Task<bool> DeleteEpisodeAsync(Guid projectId, Guid episodeId);

    Task<IReadOnlyList<DramaShotEntity>> ListShotsAsync(Guid episodeId);
    Task UpsertShotsAsync(IReadOnlyList<DramaShotEntity> shots);
    Task DeleteShotsAsync(Guid episodeId);

    Task<DramaGenerationJobEntity> CreateJobAsync(DramaGenerationJobEntity job);
    Task<DramaGenerationJobEntity?> FindJobAsync(Guid userId, Guid jobId);
    Task<DramaGenerationJobEntity?> FindActiveJobForEpisodeAsync(Guid episodeId);
    Task<IReadOnlyList<DramaGenerationJobEntity>> ListPendingJobsAsync(int limit);
    Task<bool> UpdateJobAsync(DramaGenerationJobEntity job);

    Task<IReadOnlyList<DramaProviderEntity>> ListProvidersAsync(Guid userId);
    Task<DramaProviderEntity?> FindProviderAsync(Guid userId, Guid providerId);
    Task<DramaProviderEntity?> GetActiveProviderAsync(Guid userId, string? providerName, string? purpose = null);
    Task<DramaProviderEntity> UpsertProviderAsync(DramaProviderEntity provider);
    Task<bool> DeleteProviderAsync(Guid userId, Guid providerId);
}
