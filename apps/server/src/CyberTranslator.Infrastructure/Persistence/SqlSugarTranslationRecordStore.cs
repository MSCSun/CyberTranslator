using CyberTranslator.Core.Models;
using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarTranslationRecordStore : ITranslationRecordStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarTranslationRecordStore(ISqlSugarClient db)
    {
        _db = db;
    }

    public async Task AddAsync(TranslationRecord record)
    {
        var entity = new TranslationRecordEntity
        {
            Id = record.Id,
            UserId = record.UserId,
            SourceText = record.SourceText,
            TranslatedText = record.TranslatedText,
            SourceLang = record.SourceLang,
            TargetLang = record.TargetLang,
            ModelName = record.ModelName,
            QualityScore = record.QualityScore,
            VectorId = record.VectorId,
            IsFavorite = record.IsFavorite,
            CreatedAt = record.CreatedAt.UtcDateTime
        };

        await _db.Insertable(entity).ExecuteCommandAsync();
    }

    public async Task<PagedResult<TranslationRecord>> SearchAsync(Guid userId, TranslationHistoryQuery query)
    {
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var sql = _db.Queryable<TranslationRecordEntity>()
            .Where(x => x.UserId == userId)
            .WhereIF(!string.IsNullOrWhiteSpace(query.SourceLang), x => x.SourceLang == query.SourceLang)
            .WhereIF(!string.IsNullOrWhiteSpace(query.TargetLang), x => x.TargetLang == query.TargetLang)
            .WhereIF(query.From is not null, x => x.CreatedAt >= query.From!.Value.UtcDateTime)
            .WhereIF(query.To is not null, x => x.CreatedAt <= query.To!.Value.UtcDateTime)
            .WhereIF(!string.IsNullOrWhiteSpace(query.Keyword), x => x.SourceText.Contains(query.Keyword!) || x.TranslatedText.Contains(query.Keyword!));

        var total = await sql.CountAsync();
        var entities = await sql
            .OrderBy(x => x.CreatedAt, OrderByType.Desc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<TranslationRecord>(entities.Select(ToModel).ToList(), total, page, pageSize);
    }

    public async Task<TranslationRecord?> FindAsync(Guid userId, Guid id)
    {
        var entity = await _db.Queryable<TranslationRecordEntity>().FirstAsync(x => x.UserId == userId && x.Id == id);
        return entity is null ? null : ToModel(entity);
    }

    public async Task<PagedResult<TranslationRecord>> SearchFavoritesAsync(Guid userId, TranslationHistoryQuery query)
    {
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var sql = _db.Queryable<TranslationRecordEntity>()
            .Where(x => x.UserId == userId && x.IsFavorite)
            .WhereIF(!string.IsNullOrWhiteSpace(query.SourceLang), x => x.SourceLang == query.SourceLang)
            .WhereIF(!string.IsNullOrWhiteSpace(query.TargetLang), x => x.TargetLang == query.TargetLang)
            .WhereIF(!string.IsNullOrWhiteSpace(query.Keyword), x => x.SourceText.Contains(query.Keyword!) || x.TranslatedText.Contains(query.Keyword!));

        var total = await sql.CountAsync();
        var entities = await sql.OrderBy(x => x.CreatedAt, OrderByType.Desc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<TranslationRecord>(entities.Select(ToModel).ToList(), total, page, pageSize);
    }

    public async Task<bool> SetFavoriteAsync(Guid userId, Guid id, bool isFavorite)
    {
        var rows = await _db.Updateable<TranslationRecordEntity>()
            .SetColumns(x => x.IsFavorite == isFavorite)
            .Where(x => x.UserId == userId && x.Id == id)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    private static TranslationRecord ToModel(TranslationRecordEntity entity)
    {
        return new TranslationRecord(
            entity.Id,
            entity.UserId,
            entity.SourceText,
            entity.TranslatedText,
            entity.SourceLang,
            entity.TargetLang,
            entity.ModelName,
            entity.VectorId,
            entity.QualityScore,
            entity.IsFavorite,
            new DateTimeOffset(DateTime.SpecifyKind(entity.CreatedAt, DateTimeKind.Utc)));
    }
}

