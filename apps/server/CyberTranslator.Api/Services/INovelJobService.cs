using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services;

public interface INovelJobService
{
    Task<NovelJobItem> CreateJobAsync(
        Guid userId, Guid novelId, string jobType,
        Guid? chapterId = null, Guid? volumeId = null, CancellationToken ct = default);

    Task<NovelJobItem?> GetJobAsync(Guid userId, Guid jobId, CancellationToken ct = default);
    Task<IReadOnlyList<NovelJobItem>> ListJobsAsync(Guid userId, Guid? novelId, int page, int pageSize, CancellationToken ct = default);
    Task<NovelJobItem?> GetActiveJobAsync(Guid userId, Guid novelId, string jobType, CancellationToken ct = default);

    Task UpdateProgressAsync(Guid userId, Guid jobId, double progress, string? currentStep, string? logLine = null, CancellationToken ct = default);
    Task UpdateCheckpointAsync(Guid userId, Guid jobId, string checkpointJson, CancellationToken ct = default);
    Task AppendStreamTextAsync(Guid userId, Guid jobId, string chunk, CancellationToken ct = default);

    Task MarkRunningAsync(Guid userId, Guid jobId, CancellationToken ct = default);
    Task MarkPausedAsync(Guid userId, Guid jobId, string? reason = null, CancellationToken ct = default);
    Task MarkCompletedAsync(Guid userId, Guid jobId, CancellationToken ct = default);
    Task MarkFailedAsync(Guid userId, Guid jobId, string error, CancellationToken ct = default);
    Task MarkCancelledAsync(Guid userId, Guid jobId, CancellationToken ct = default);
    Task DeleteJobAsync(Guid userId, Guid jobId, CancellationToken ct = default);

    NovelJobItem MapEntity(NovelGenerationJobEntity entity);
}

public sealed class NovelJobService : INovelJobService
{
    private readonly INovelStore _store;

    public NovelJobService(INovelStore store)
    {
        _store = store;
    }

    public async Task<NovelJobItem> CreateJobAsync(
        Guid userId, Guid novelId, string jobType,
        Guid? chapterId = null, Guid? volumeId = null, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var job = new NovelGenerationJobEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            NovelId = novelId,
            ChapterId = chapterId,
            VolumeId = volumeId,
            JobType = jobType,
            Status = 0,
            Progress = 0,
            CreatedAt = now,
            UpdatedAt = now
        };
        await _store.CreateGenerationJobAsync(job);
        return MapEntity(job);
    }

    public async Task<NovelJobItem?> GetJobAsync(Guid userId, Guid jobId, CancellationToken ct = default)
    {
        var job = await _store.GetGenerationJobAsync(userId, jobId);
        return job is null ? null : MapEntity(job);
    }

    public async Task<IReadOnlyList<NovelJobItem>> ListJobsAsync(
        Guid userId, Guid? novelId, int page, int pageSize, CancellationToken ct = default)
    {
        var jobs = await _store.ListGenerationJobsAsync(userId, novelId, page, pageSize);
        return jobs.Select(MapEntity).ToList();
    }

    public async Task<NovelJobItem?> GetActiveJobAsync(
        Guid userId, Guid novelId, string jobType, CancellationToken ct = default)
    {
        var job = await _store.GetActiveGenerationJobAsync(userId, novelId, jobType);
        return job is null ? null : MapEntity(job);
    }

    public async Task UpdateProgressAsync(
        Guid userId, Guid jobId, double progress, string? currentStep,
        string? logLine = null, CancellationToken ct = default)
    {
        var job = await RequireJobAsync(userId, jobId);
        job.Progress = Math.Clamp(progress, 0, 100);
        job.CurrentStep = currentStep;
        job.Status = 1;
        if (!string.IsNullOrWhiteSpace(logLine))
        {
            job.LogText = AppendLog(job.LogText, logLine);
        }
        job.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateGenerationJobAsync(job);
    }

    public async Task UpdateCheckpointAsync(Guid userId, Guid jobId, string checkpointJson, CancellationToken ct = default)
    {
        var job = await RequireJobAsync(userId, jobId);
        job.CheckpointJson = checkpointJson;
        job.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateGenerationJobAsync(job);
    }

    public async Task AppendStreamTextAsync(Guid userId, Guid jobId, string chunk, CancellationToken ct = default)
    {
        var job = await RequireJobAsync(userId, jobId);
        job.StreamText = (job.StreamText ?? string.Empty) + chunk;
        job.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateGenerationJobAsync(job);
    }

    public async Task MarkRunningAsync(Guid userId, Guid jobId, CancellationToken ct = default)
    {
        var job = await RequireJobAsync(userId, jobId);
        job.Status = 1;
        job.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateGenerationJobAsync(job);
    }

    public async Task MarkPausedAsync(Guid userId, Guid jobId, string? reason = null, CancellationToken ct = default)
    {
        var job = await RequireJobAsync(userId, jobId);
        job.Status = 2;
        job.LastError = reason;
        job.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateGenerationJobAsync(job);
    }

    public async Task MarkCompletedAsync(Guid userId, Guid jobId, CancellationToken ct = default)
    {
        var job = await RequireJobAsync(userId, jobId);
        job.Status = 3;
        job.Progress = 100;
        job.CompletedAt = DateTime.UtcNow;
        job.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateGenerationJobAsync(job);
    }

    public async Task MarkFailedAsync(Guid userId, Guid jobId, string error, CancellationToken ct = default)
    {
        var job = await _store.GetGenerationJobAsync(userId, jobId);
        if (job is null) return;

        job.Status = 4;
        job.LastError = error;
        job.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateGenerationJobAsync(job);
    }

    public async Task MarkCancelledAsync(Guid userId, Guid jobId, CancellationToken ct = default)
    {
        var job = await RequireJobAsync(userId, jobId);
        job.Status = 5;
        job.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateGenerationJobAsync(job);
    }

    public async Task DeleteJobAsync(Guid userId, Guid jobId, CancellationToken ct = default)
    {
        var job = await RequireJobAsync(userId, jobId);
        if (job.Status == 1)
        {
            throw new InvalidOperationException("任务正在运行，请先暂停后再删除。");
        }

        await _store.DeleteGenerationJobAsync(userId, jobId);

        if (job.JobType == "reference_parse")
        {
            var novel = await _store.FindByIdAsync(userId, job.NovelId);
            if (novel is not null && novel.ProjectType == 1 && novel.ParseStatus != 3)
            {
                novel.ParseStatus = 0;
                novel.Status = 0;
                novel.UpdatedAt = DateTime.UtcNow;
                await _store.UpdateAsync(novel);
            }
        }
    }

    public NovelJobItem MapEntity(NovelGenerationJobEntity entity) => new(
        entity.Id,
        entity.NovelId,
        entity.ChapterId,
        entity.VolumeId,
        entity.JobType,
        entity.Status,
        entity.Progress,
        entity.CurrentStep,
        entity.LogText,
        entity.CheckpointJson,
        entity.StreamText,
        entity.LastError,
        entity.CreatedAt,
        entity.UpdatedAt,
        entity.CompletedAt);

    private async Task<NovelGenerationJobEntity> RequireJobAsync(Guid userId, Guid jobId)
    {
        return await _store.GetGenerationJobAsync(userId, jobId)
            ?? throw new InvalidOperationException("任务不存在或无权访问。");
    }

    private static string AppendLog(string? existing, string line)
    {
        var entry = $"[{DateTime.UtcNow:HH:mm:ss}] {line}";
        return string.IsNullOrWhiteSpace(existing) ? entry : existing + "\n" + entry;
    }
}
