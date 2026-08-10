using CyberTranslator.Core.Models;
using CyberTranslator.Infrastructure.Abstractions;
using System.Collections.Concurrent;
using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services;

public sealed class InMemoryTranslationRecordStore : ITranslationRecordStore
{
    private readonly ConcurrentDictionary<Guid, TranslationRecord> _records = new();

    public Task AddAsync(TranslationRecord record)
    {
        _records[record.Id] = record;
        return Task.CompletedTask;
    }

    public Task<PagedResult<TranslationRecord>> SearchAsync(Guid userId, TranslationHistoryQuery query)
    {
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var items = _records.Values
            .Where(x => x.UserId == userId)
            .Where(x => string.IsNullOrWhiteSpace(query.SourceLang) || x.SourceLang == query.SourceLang)
            .Where(x => string.IsNullOrWhiteSpace(query.TargetLang) || x.TargetLang == query.TargetLang)
            .Where(x => string.IsNullOrWhiteSpace(query.Keyword) || x.SourceText.Contains(query.Keyword, StringComparison.OrdinalIgnoreCase) || x.TranslatedText.Contains(query.Keyword, StringComparison.OrdinalIgnoreCase))
            .Where(x => query.From is null || x.CreatedAt >= query.From)
            .Where(x => query.To is null || x.CreatedAt <= query.To)
            .OrderByDescending(x => x.CreatedAt)
            .ToList();

        var paged = items.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new PagedResult<TranslationRecord>(paged, items.Count, page, pageSize));
    }

    public Task<TranslationRecord?> FindAsync(Guid userId, Guid id)
    {
        _records.TryGetValue(id, out var record);
        return Task.FromResult(record?.UserId == userId ? record : null);
    }

    public Task<PagedResult<TranslationRecord>> SearchFavoritesAsync(Guid userId, TranslationHistoryQuery query)
    {
        var favoriteQuery = query;
        var page = Math.Max(favoriteQuery.Page, 1);
        var pageSize = Math.Clamp(favoriteQuery.PageSize, 1, 100);
        var items = _records.Values
            .Where(x => x.UserId == userId && x.IsFavorite)
            .Where(x => string.IsNullOrWhiteSpace(favoriteQuery.SourceLang) || x.SourceLang == favoriteQuery.SourceLang)
            .Where(x => string.IsNullOrWhiteSpace(favoriteQuery.TargetLang) || x.TargetLang == favoriteQuery.TargetLang)
            .Where(x => string.IsNullOrWhiteSpace(favoriteQuery.Keyword) || x.SourceText.Contains(favoriteQuery.Keyword, StringComparison.OrdinalIgnoreCase) || x.TranslatedText.Contains(favoriteQuery.Keyword, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.CreatedAt)
            .ToList();
        var paged = items.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new PagedResult<TranslationRecord>(paged, items.Count, page, pageSize));
    }

    public Task<bool> SetFavoriteAsync(Guid userId, Guid id, bool isFavorite)
    {
        if (!_records.TryGetValue(id, out var record) || record.UserId != userId)
        {
            return Task.FromResult(false);
        }

        _records[id] = record with { IsFavorite = isFavorite };
        return Task.FromResult(true);
    }
}
