using CyberTranslator.Core.Models;
using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarCommonPhraseStore : ICommonPhraseStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarCommonPhraseStore(ISqlSugarClient db)
    {
        _db = db;
    }

    public async Task<PagedResult<CommonPhrase>> SearchAsync(Guid userId, CommonPhraseQuery query)
    {
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var sql = _db.Queryable<CommonPhraseEntity>()
            .Where(x => x.UserId == userId)
            .WhereIF(!string.IsNullOrWhiteSpace(query.SourceLang), x => x.SourceLang == query.SourceLang)
            .WhereIF(!string.IsNullOrWhiteSpace(query.TargetLang), x => x.TargetLang == query.TargetLang)
            .WhereIF(!string.IsNullOrWhiteSpace(query.Keyword), x => x.SourceText.Contains(query.Keyword!) || x.TranslatedText!.Contains(query.Keyword!) || x.Tags!.Contains(query.Keyword!));

        var total = await sql.CountAsync();
        var entities = await sql.OrderBy(x => x.CreatedAt, OrderByType.Desc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<CommonPhrase>(entities.Select(ToModel).ToList(), total, page, pageSize);
    }

    public async Task<CommonPhrase> CreateAsync(Guid userId, CommonPhraseRequest request)
    {
        var entity = new CommonPhraseEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SourceText = request.SourceText,
            TranslatedText = request.TranslatedText,
            SourceLang = request.SourceLang,
            TargetLang = request.TargetLang,
            Tags = request.Tags,
            CreatedAt = DateTime.UtcNow
        };
        await _db.Insertable(entity).ExecuteCommandAsync();
        return ToModel(entity);
    }

    public async Task<CommonPhrase?> UpdateAsync(Guid userId, Guid id, CommonPhraseRequest request)
    {
        var entity = await _db.Queryable<CommonPhraseEntity>().FirstAsync(x => x.UserId == userId && x.Id == id);
        if (entity is null)
        {
            return null;
        }

        entity.SourceText = request.SourceText;
        entity.TranslatedText = request.TranslatedText;
        entity.SourceLang = request.SourceLang;
        entity.TargetLang = request.TargetLang;
        entity.Tags = request.Tags;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(entity).ExecuteCommandAsync();
        return ToModel(entity);
    }

    public async Task<bool> DeleteAsync(Guid userId, Guid id)
    {
        var rows = await _db.Deleteable<CommonPhraseEntity>().Where(x => x.UserId == userId && x.Id == id).ExecuteCommandAsync();
        return rows > 0;
    }

    private static CommonPhrase ToModel(CommonPhraseEntity entity)
    {
        return new CommonPhrase(
            entity.Id,
            entity.UserId,
            entity.SourceText,
            entity.TranslatedText,
            entity.SourceLang,
            entity.TargetLang,
            entity.Tags,
            new DateTimeOffset(DateTime.SpecifyKind(entity.CreatedAt, DateTimeKind.Utc)),
            entity.UpdatedAt is null ? null : new DateTimeOffset(DateTime.SpecifyKind(entity.UpdatedAt.Value, DateTimeKind.Utc)));
    }
}

