using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Infrastructure.Normalization;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarNovelStore : INovelStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarNovelStore(ISqlSugarClient db)
    {
        _db = db;
    }

    // ─── Novel ────────────────────────────────────────────

    public async Task<NovelEntity> CreateAsync(NovelEntity novel)
    {
        await _db.Insertable(novel).ExecuteCommandAsync();
        return novel;
    }

    public async Task<NovelEntity?> FindByIdAsync(Guid userId, Guid novelId)
    {
        return await _db.Queryable<NovelEntity>()
            .FirstAsync(x => x.UserId == userId && x.Id == novelId);
    }

    public async Task<IReadOnlyList<NovelEntity>> ListAsync(Guid userId, int page, int pageSize)
    {
        var items = await _db.Queryable<NovelEntity>()
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.UpdatedAt ?? x.CreatedAt, OrderByType.Desc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
        return items;
    }

    public async Task<IReadOnlyList<NovelEntity>> ListByProjectTypeAsync(
        Guid userId, int projectType, int page, int pageSize, int? fictionFormat = null)
    {
        var query = _db.Queryable<NovelEntity>()
            .Where(x => x.UserId == userId && x.ProjectType == projectType);
        if (fictionFormat.HasValue)
        {
            query = query.Where(x => x.FictionFormat == fictionFormat.Value);
        }

        return await query
            .OrderBy(x => x.UpdatedAt ?? x.CreatedAt, OrderByType.Desc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
    }

    public async Task<int> CountAsync(Guid userId)
    {
        return await _db.Queryable<NovelEntity>()
            .Where(x => x.UserId == userId)
            .CountAsync();
    }

    public async Task<bool> UpdateAsync(NovelEntity novel)
    {
        var rows = await _db.Updateable(novel)
            .WhereColumns(x => x.Id)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<bool> UpdateStatusAsync(Guid userId, Guid novelId, int status)
    {
        var rows = await _db.Updateable<NovelEntity>()
            .SetColumns(x => x.Status == status)
            .SetColumns(x => x.UpdatedAt == DateTime.UtcNow)
            .Where(x => x.UserId == userId && x.Id == novelId)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<bool> DeleteAsync(Guid userId, Guid novelId)
    {
        var rows = await _db.Deleteable<NovelEntity>()
            .Where(x => x.UserId == userId && x.Id == novelId)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    // ─── Characters ───────────────────────────────────────

    public async Task ClearCharactersAsync(Guid novelId)
    {
        await _db.Deleteable<NovelCharacterEntity>()
            .Where(x => x.NovelId == novelId)
            .ExecuteCommandAsync();
    }

    public async Task AddCharactersAsync(IEnumerable<NovelCharacterEntity> characters)
    {
        var list = characters.ToList();
        if (list.Count == 0) return;
        foreach (var character in list)
        {
            NovelCharacterNormalizer.ApplyToEntity(character);
        }
        await _db.Insertable(list).ExecuteCommandAsync();
    }

    public async Task<IReadOnlyList<NovelCharacterEntity>> GetCharactersAsync(Guid novelId)
    {
        return await _db.Queryable<NovelCharacterEntity>()
            .Where(x => x.NovelId == novelId)
            .OrderBy(x => x.SortOrder)
            .ToListAsync();
    }

    public async Task<bool> UpdateCharacterAsync(NovelCharacterEntity character)
    {
        NovelCharacterNormalizer.ApplyToEntity(character);
        var rows = await _db.Updateable(character)
            .Where(x => x.Id == character.Id && x.NovelId == character.NovelId)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<bool> DeleteCharacterAsync(Guid novelId, Guid characterId)
    {
        var rows = await _db.Deleteable<NovelCharacterEntity>()
            .Where(x => x.NovelId == novelId && x.Id == characterId)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task DeleteRelationsForCharacterAsync(Guid novelId, Guid characterId)
    {
        await _db.Deleteable<NovelCharacterRelationEntity>()
            .Where(x => x.NovelId == novelId
                        && (x.CharacterAId == characterId || x.CharacterBId == characterId))
            .ExecuteCommandAsync();
    }

    // ─── Character Relations ──────────────────────────────

    public async Task ClearRelationsAsync(Guid novelId)
    {
        await _db.Deleteable<NovelCharacterRelationEntity>()
            .Where(x => x.NovelId == novelId)
            .ExecuteCommandAsync();
    }

    public async Task AddRelationsAsync(IEnumerable<NovelCharacterRelationEntity> relations)
    {
        await _db.Insertable(relations.ToList()).ExecuteCommandAsync();
    }

    public async Task<IReadOnlyList<NovelCharacterRelationEntity>> GetRelationsAsync(Guid novelId)
    {
        return await _db.Queryable<NovelCharacterRelationEntity>()
            .Where(x => x.NovelId == novelId)
            .ToListAsync();
    }

    // ─── Chapters ─────────────────────────────────────────

    public async Task AddChaptersAsync(IEnumerable<NovelChapterEntity> chapters)
    {
        var list = chapters.ToList();
        foreach (var chapter in list)
        {
            NovelChapterNormalizer.ApplyToEntity(chapter);
        }

        await _db.Insertable(list).ExecuteCommandAsync();
    }

    public async Task<IReadOnlyList<NovelChapterEntity>> GetChaptersAsync(Guid novelId)
    {
        return await _db.Queryable<NovelChapterEntity>()
            .Where(x => x.NovelId == novelId)
            .OrderBy(x => x.SortOrder)
            .ToListAsync();
    }

    public async Task<bool> UpdateChapterStatusAsync(Guid userId, Guid chapterId, int status)
    {
        var rows = await _db.Updateable<NovelChapterEntity>()
            .SetColumns(x => x.Status == status)
            .SetColumns(x => x.GeneratedAt == DateTime.UtcNow)
            .Where(x => x.Id == chapterId)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<bool> UpdateChapterOutlineAsync(NovelChapterEntity chapter)
    {
        NovelChapterNormalizer.ApplyToEntity(chapter);
        var rows = await _db.Updateable(chapter)
            .UpdateColumns(x => new { x.Title, x.Description })
            .Where(x => x.Id == chapter.Id && x.NovelId == chapter.NovelId)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    public async Task<bool> DeleteChapterAsync(Guid novelId, Guid chapterId)
    {
        await _db.Deleteable<NovelContentEntity>()
            .Where(x => x.NovelId == novelId && x.ChapterId == chapterId)
            .ExecuteCommandAsync();
        var rows = await _db.Deleteable<NovelChapterEntity>()
            .Where(x => x.NovelId == novelId && x.Id == chapterId)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    // ─── Analysis / Volumes / Jobs / Exports ─────────────

    public async Task UpsertAnalysisAsync(NovelAnalysisEntity analysis)
    {
        var existing = await _db.Queryable<NovelAnalysisEntity>()
            .FirstAsync(x => x.NovelId == analysis.NovelId);
        if (existing is null)
        {
            await _db.Insertable(analysis).ExecuteCommandAsync();
            return;
        }

        analysis.Id = existing.Id;
        analysis.CreatedAt = existing.CreatedAt;
        analysis.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(analysis).WhereColumns(x => x.Id).ExecuteCommandAsync();
    }

    public async Task<NovelAnalysisEntity?> GetAnalysisAsync(Guid novelId)
    {
        return await _db.Queryable<NovelAnalysisEntity>()
            .FirstAsync(x => x.NovelId == novelId);
    }

    public async Task AddVolumesAsync(IEnumerable<NovelVolumeEntity> volumes)
    {
        var list = volumes.ToList();
        if (list.Count == 0) return;
        var novelId = list[0].NovelId;
        await _db.Deleteable<NovelVolumeEntity>().Where(x => x.NovelId == novelId).ExecuteCommandAsync();
        await _db.Insertable(list).ExecuteCommandAsync();
    }

    public async Task<IReadOnlyList<NovelVolumeEntity>> GetVolumesAsync(Guid novelId)
    {
        return await _db.Queryable<NovelVolumeEntity>()
            .Where(x => x.NovelId == novelId)
            .OrderBy(x => x.VolumeNumber)
            .ToListAsync();
    }

    public async Task UpdateVolumeAsync(NovelVolumeEntity volume)
    {
        volume.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(volume).WhereColumns(x => x.Id).ExecuteCommandAsync();
    }

    public async Task<NovelGenerationJobEntity> CreateGenerationJobAsync(NovelGenerationJobEntity job)
    {
        await _db.Insertable(job).ExecuteCommandAsync();
        return job;
    }

    public async Task UpdateGenerationJobAsync(NovelGenerationJobEntity job)
    {
        await _db.Updateable(job).WhereColumns(x => x.Id).ExecuteCommandAsync();
    }

    public async Task<NovelGenerationJobEntity?> GetGenerationJobAsync(Guid userId, Guid jobId)
    {
        var items = await _db.Queryable<NovelGenerationJobEntity>()
            .Where(x => x.UserId == userId && x.Id == jobId)
            .Take(1)
            .ToListAsync();
        return items.FirstOrDefault();
    }

    public async Task<IReadOnlyList<NovelGenerationJobEntity>> ListGenerationJobsAsync(
        Guid userId, Guid? novelId, int page, int pageSize)
    {
        var query = _db.Queryable<NovelGenerationJobEntity>().Where(x => x.UserId == userId);
        if (novelId.HasValue)
        {
            query = query.Where(x => x.NovelId == novelId.Value);
        }

        return await query
            .OrderBy(x => x.CreatedAt, OrderByType.Desc)
            .Skip(Math.Max(0, (page - 1) * pageSize))
            .Take(Math.Max(1, pageSize))
            .ToListAsync();
    }

    public async Task<NovelGenerationJobEntity?> GetActiveGenerationJobAsync(
        Guid userId, Guid novelId, string jobType)
    {
        return await _db.Queryable<NovelGenerationJobEntity>()
            .Where(x => x.UserId == userId && x.NovelId == novelId && x.JobType == jobType)
            .Where(x => x.Status == 0 || x.Status == 1 || x.Status == 2)
            .OrderBy(x => x.CreatedAt, OrderByType.Desc)
            .FirstAsync();
    }

    public async Task DeleteGenerationJobAsync(Guid userId, Guid jobId)
    {
        await _db.Deleteable<NovelGenerationJobEntity>()
            .Where(x => x.UserId == userId && x.Id == jobId)
            .ExecuteCommandAsync();
    }

    public async Task<IReadOnlyList<(DateOnly Date, int Count)>> GetDailyChapterGenerationCountsAsync(
        Guid userId, DateOnly startDate, DateOnly endDate)
    {
        var rangeStart = startDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var rangeEnd = endDate.ToDateTime(new TimeOnly(23, 59, 59), DateTimeKind.Utc);

        var jobs = await _db.Queryable<NovelGenerationJobEntity>()
            .Where(x => x.UserId == userId
                && x.JobType == "chapter_content"
                && x.Status == 3)
            .ToListAsync();

        var jobCounts = jobs
            .Select(j => j.CompletedAt ?? j.UpdatedAt ?? j.CreatedAt)
            .Where(dt => dt >= rangeStart && dt <= rangeEnd)
            .GroupBy(dt => DateOnly.FromDateTime(dt.Date))
            .ToDictionary(g => g.Key, g => g.Count());

        if (jobCounts.Count > 0)
        {
            return jobCounts.Select(kv => (kv.Key, kv.Value)).ToList();
        }

        var novelIds = await _db.Queryable<NovelEntity>()
            .Where(n => n.UserId == userId)
            .Select(n => n.Id)
            .ToListAsync();

        if (novelIds.Count == 0)
        {
            return [];
        }

        var contents = await _db.Queryable<NovelContentEntity>()
            .Where(c => novelIds.Contains(c.NovelId))
            .ToListAsync();

        return contents
            .Where(c => c.CreatedAt >= rangeStart && c.CreatedAt <= rangeEnd)
            .GroupBy(c => DateOnly.FromDateTime(c.CreatedAt.Date))
            .Select(g => (g.Key, g.Count()))
            .ToList();
    }

    public async Task AddExportAsync(NovelExportEntity export)
    {
        await _db.Insertable(export).ExecuteCommandAsync();
    }

    public async Task<IReadOnlyList<NovelExportEntity>> GetExportsAsync(Guid novelId)
    {
        return await _db.Queryable<NovelExportEntity>()
            .Where(x => x.NovelId == novelId)
            .OrderBy(x => x.CreatedAt, OrderByType.Desc)
            .ToListAsync();
    }

    public async Task<NovelExportEntity?> GetExportAsync(Guid novelId, Guid exportId)
    {
        return await _db.Queryable<NovelExportEntity>()
            .FirstAsync(x => x.NovelId == novelId && x.Id == exportId);
    }

    // ─── Content ──────────────────────────────────────────

    public async Task UpsertContentAsync(NovelContentEntity content)
    {
        var existingItems = await _db.Queryable<NovelContentEntity>()
            .Where(x => x.NovelId == content.NovelId && x.ChapterId == content.ChapterId)
            .Take(1)
            .ToListAsync();
        var existing = existingItems.FirstOrDefault();

        if (existing is null)
        {
            await _db.Insertable(content).ExecuteCommandAsync();
        }
        else
        {
            content.Id = existing.Id;
            content.CreatedAt = existing.CreatedAt;
            await _db.Updateable(content)
                .WhereColumns(x => x.Id)
                .ExecuteCommandAsync();
        }
    }

    public async Task<NovelContentEntity?> GetContentAsync(Guid novelId, Guid chapterId)
    {
        var items = await _db.Queryable<NovelContentEntity>()
            .Where(x => x.NovelId == novelId && x.ChapterId == chapterId)
            .Take(1)
            .ToListAsync();
        return items.FirstOrDefault();
    }

    public async Task<IReadOnlyList<NovelContentEntity>> GetAllContentsAsync(Guid novelId)
    {
        return await _db.Queryable<NovelContentEntity>()
            .Where(x => x.NovelId == novelId)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync();
    }

    // ─── Reference Chapters ───────────────────────────────

    public async Task ClearReferenceChaptersAsync(Guid novelId)
    {
        await _db.Deleteable<NovelReferenceChapterEntity>()
            .Where(x => x.NovelId == novelId)
            .ExecuteCommandAsync();
    }

    public async Task AddReferenceChaptersAsync(IEnumerable<NovelReferenceChapterEntity> chapters)
    {
        await _db.Insertable(chapters.ToList()).ExecuteCommandAsync();
    }

    public async Task<IReadOnlyList<NovelReferenceChapterEntity>> GetReferenceChaptersAsync(Guid novelId)
    {
        return await _db.Queryable<NovelReferenceChapterEntity>()
            .Where(x => x.NovelId == novelId)
            .OrderBy(x => x.ChapterNumber)
            .ToListAsync();
    }

    public async Task UpdateReferenceChapterAsync(NovelReferenceChapterEntity chapter)
    {
        await _db.Updateable(chapter)
            .WhereColumns(x => x.Id)
            .ExecuteCommandAsync();
    }

    public async Task MarkReferenceChaptersSampledAsync(Guid novelId, IReadOnlyList<int> chapterNumbers)
    {
        if (chapterNumbers.Count == 0) return;
        await _db.Updateable<NovelReferenceChapterEntity>()
            .SetColumns(x => x.IsSampled == true)
            .Where(x => x.NovelId == novelId && chapterNumbers.Contains(x.ChapterNumber))
            .ExecuteCommandAsync();
    }
}

