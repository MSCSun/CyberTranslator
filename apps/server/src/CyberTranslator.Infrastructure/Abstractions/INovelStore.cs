using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface INovelStore
{
    // Novel
    Task<NovelEntity> CreateAsync(NovelEntity novel);
    Task<NovelEntity?> FindByIdAsync(Guid userId, Guid novelId);
    Task<IReadOnlyList<NovelEntity>> ListAsync(Guid userId, int page, int pageSize);
    Task<IReadOnlyList<NovelEntity>> ListByProjectTypeAsync(Guid userId, int projectType, int page, int pageSize, int? fictionFormat = null);
    Task<int> CountAsync(Guid userId);
    Task<bool> UpdateAsync(NovelEntity novel);
    Task<bool> UpdateStatusAsync(Guid userId, Guid novelId, int status);
    Task<bool> DeleteAsync(Guid userId, Guid novelId);

    // Characters
    Task ClearCharactersAsync(Guid novelId);
    Task AddCharactersAsync(IEnumerable<NovelCharacterEntity> characters);
    Task<IReadOnlyList<NovelCharacterEntity>> GetCharactersAsync(Guid novelId);
    Task<bool> UpdateCharacterAsync(NovelCharacterEntity character);
    Task<bool> DeleteCharacterAsync(Guid novelId, Guid characterId);
    Task DeleteRelationsForCharacterAsync(Guid novelId, Guid characterId);

    // Character Relations
    Task ClearRelationsAsync(Guid novelId);
    Task AddRelationsAsync(IEnumerable<NovelCharacterRelationEntity> relations);
    Task<IReadOnlyList<NovelCharacterRelationEntity>> GetRelationsAsync(Guid novelId);

    // Chapters
    Task AddChaptersAsync(IEnumerable<NovelChapterEntity> chapters);
    Task<IReadOnlyList<NovelChapterEntity>> GetChaptersAsync(Guid novelId);
    Task<bool> UpdateChapterStatusAsync(Guid userId, Guid chapterId, int status);
    Task<bool> UpdateChapterOutlineAsync(NovelChapterEntity chapter);
    Task<bool> DeleteChapterAsync(Guid novelId, Guid chapterId);

    // Volumes
    Task UpsertAnalysisAsync(NovelAnalysisEntity analysis);
    Task<NovelAnalysisEntity?> GetAnalysisAsync(Guid novelId);
    Task AddVolumesAsync(IEnumerable<NovelVolumeEntity> volumes);
    Task<IReadOnlyList<NovelVolumeEntity>> GetVolumesAsync(Guid novelId);
    Task UpdateVolumeAsync(NovelVolumeEntity volume);

    // Generation jobs
    Task<NovelGenerationJobEntity> CreateGenerationJobAsync(NovelGenerationJobEntity job);
    Task UpdateGenerationJobAsync(NovelGenerationJobEntity job);
    Task<NovelGenerationJobEntity?> GetGenerationJobAsync(Guid userId, Guid jobId);
    Task<IReadOnlyList<NovelGenerationJobEntity>> ListGenerationJobsAsync(Guid userId, Guid? novelId, int page, int pageSize);
    Task<NovelGenerationJobEntity?> GetActiveGenerationJobAsync(Guid userId, Guid novelId, string jobType);
    Task DeleteGenerationJobAsync(Guid userId, Guid jobId);
    Task<IReadOnlyList<(DateOnly Date, int Count)>> GetDailyChapterGenerationCountsAsync(
        Guid userId, DateOnly startDate, DateOnly endDate);

    // Exports
    Task AddExportAsync(NovelExportEntity export);
    Task<IReadOnlyList<NovelExportEntity>> GetExportsAsync(Guid novelId);
    Task<NovelExportEntity?> GetExportAsync(Guid novelId, Guid exportId);

    // Content
    Task UpsertContentAsync(NovelContentEntity content);
    Task<NovelContentEntity?> GetContentAsync(Guid novelId, Guid chapterId);
    Task<IReadOnlyList<NovelContentEntity>> GetAllContentsAsync(Guid novelId);

    // Reference chapters
    Task ClearReferenceChaptersAsync(Guid novelId);
    Task AddReferenceChaptersAsync(IEnumerable<NovelReferenceChapterEntity> chapters);
    Task<IReadOnlyList<NovelReferenceChapterEntity>> GetReferenceChaptersAsync(Guid novelId);
    Task UpdateReferenceChapterAsync(NovelReferenceChapterEntity chapter);
    Task MarkReferenceChaptersSampledAsync(Guid novelId, IReadOnlyList<int> chapterNumbers);
}
