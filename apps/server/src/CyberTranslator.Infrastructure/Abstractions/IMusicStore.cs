using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface IMusicStore
{
    Task<MusicProjectEntity> CreateProjectAsync(MusicProjectEntity project);
    Task<MusicProjectEntity?> FindProjectAsync(Guid userId, Guid projectId);
    Task<IReadOnlyList<MusicProjectEntity>> ListProjectsAsync(Guid userId, int page, int pageSize);
    Task<int> CountProjectsAsync(Guid userId);
    Task<bool> UpdateProjectAsync(MusicProjectEntity project);
    Task<bool> DeleteProjectAsync(Guid userId, Guid projectId);

    Task<MusicTrackEntity> CreateTrackAsync(MusicTrackEntity track);
    Task<MusicTrackEntity?> FindTrackAsync(Guid projectId, Guid trackId);
    Task<IReadOnlyList<MusicTrackEntity>> ListTracksAsync(Guid projectId);
    Task<bool> UpdateTrackAsync(MusicTrackEntity track);
    Task<bool> DeleteTrackAsync(Guid projectId, Guid trackId);

    Task<MusicGenerationJobEntity> CreateJobAsync(MusicGenerationJobEntity job);
    Task<MusicGenerationJobEntity?> FindJobAsync(Guid userId, Guid jobId);
    Task<MusicGenerationJobEntity?> FindActiveJobForTrackAsync(Guid trackId);
    Task<MusicGenerationJobEntity?> FindLatestCompletedJobForTrackAsync(Guid trackId, string? providerName = null);
    Task<IReadOnlyList<MusicGenerationJobEntity>> ListPendingJobsAsync(int limit);
    Task<bool> UpdateJobAsync(MusicGenerationJobEntity job);

    Task<IReadOnlyList<MusicProviderEntity>> ListProvidersAsync(Guid userId);
    Task<MusicProviderEntity?> FindProviderAsync(Guid userId, Guid providerId);
    Task<MusicProviderEntity?> GetActiveProviderAsync(Guid userId, string? providerName);
    Task<MusicProviderEntity> UpsertProviderAsync(MusicProviderEntity provider);
    Task<bool> DeleteProviderAsync(Guid userId, Guid providerId);
}
