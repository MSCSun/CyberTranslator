using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;
using SqlSugar;

namespace CyberTranslator.Api.Services.Prototype;

public interface IPrototypeStore
{
    Task<PrototypeProjectEntity> CreateProjectAsync(PrototypeProjectEntity project);
    Task<PrototypeProjectEntity?> FindProjectAsync(Guid userId, Guid projectId);
    Task<IReadOnlyList<PrototypeProjectEntity>> ListProjectsAsync(Guid userId);
    Task UpdateProjectAsync(PrototypeProjectEntity project);
    Task<bool> DeleteProjectAsync(Guid userId, Guid projectId);

    Task<PrototypeGenerationEntity> CreateGenerationAsync(PrototypeGenerationEntity generation);
    Task<PrototypeGenerationEntity?> FindGenerationAsync(Guid generationId);
    Task<IReadOnlyList<PrototypeGenerationEntity>> ListGenerationsAsync(Guid projectId);
    Task UpdateGenerationAsync(PrototypeGenerationEntity generation);

    Task AddEventAsync(PrototypeEventEntity evt);
    Task<IReadOnlyList<PrototypeEventEntity>> ListEventsAsync(Guid generationId);
}

public sealed class SqlSugarPrototypeStore : IPrototypeStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarPrototypeStore(ISqlSugarClient db) => _db = db;

    public async Task<PrototypeProjectEntity> CreateProjectAsync(PrototypeProjectEntity project)
    {
        await _db.Insertable(project).ExecuteCommandAsync();
        return project;
    }

    public Task<PrototypeProjectEntity?> FindProjectAsync(Guid userId, Guid projectId) =>
        _db.Queryable<PrototypeProjectEntity>().FirstAsync(x => x.UserId == userId && x.Id == projectId);

    public async Task<IReadOnlyList<PrototypeProjectEntity>> ListProjectsAsync(Guid userId) =>
        await _db.Queryable<PrototypeProjectEntity>()
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.UpdatedAt, OrderByType.Desc)
            .OrderBy(x => x.CreatedAt, OrderByType.Desc)
            .ToListAsync();

    public Task UpdateProjectAsync(PrototypeProjectEntity project) =>
        _db.Updateable(project).ExecuteCommandAsync();

    public async Task<bool> DeleteProjectAsync(Guid userId, Guid projectId)
    {
        var project = await FindProjectAsync(userId, projectId);
        if (project is null) return false;

        var gens = await ListGenerationsAsync(projectId);
        foreach (var g in gens)
        {
            await _db.Deleteable<PrototypeEventEntity>().Where(e => e.GenerationId == g.Id).ExecuteCommandAsync();
        }

        await _db.Deleteable<PrototypeGenerationEntity>().Where(g => g.ProjectId == projectId).ExecuteCommandAsync();
        await _db.Deleteable<PrototypeProjectEntity>().Where(p => p.Id == projectId).ExecuteCommandAsync();
        return true;
    }

    public async Task<PrototypeGenerationEntity> CreateGenerationAsync(PrototypeGenerationEntity generation)
    {
        await _db.Insertable(generation).ExecuteCommandAsync();
        return generation;
    }

    public Task<PrototypeGenerationEntity?> FindGenerationAsync(Guid generationId) =>
        _db.Queryable<PrototypeGenerationEntity>().FirstAsync(x => x.Id == generationId);

    public async Task<IReadOnlyList<PrototypeGenerationEntity>> ListGenerationsAsync(Guid projectId) =>
        await _db.Queryable<PrototypeGenerationEntity>()
            .Where(x => x.ProjectId == projectId)
            .OrderBy(x => x.CreatedAt, OrderByType.Desc)
            .ToListAsync();

    public Task UpdateGenerationAsync(PrototypeGenerationEntity generation) =>
        _db.Updateable(generation).ExecuteCommandAsync();

    public Task AddEventAsync(PrototypeEventEntity evt) =>
        _db.Insertable(evt).ExecuteCommandAsync();

    public async Task<IReadOnlyList<PrototypeEventEntity>> ListEventsAsync(Guid generationId) =>
        await _db.Queryable<PrototypeEventEntity>()
            .Where(x => x.GenerationId == generationId)
            .OrderBy(x => x.CreatedAt, OrderByType.Asc)
            .ToListAsync();
}
