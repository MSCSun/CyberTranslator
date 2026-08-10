using CyberTranslator.Core.Models;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface ITranslationRecordStore
{
    Task AddAsync(TranslationRecord record);
    Task<PagedResult<TranslationRecord>> SearchAsync(Guid userId, TranslationHistoryQuery query);
    Task<PagedResult<TranslationRecord>> SearchFavoritesAsync(Guid userId, TranslationHistoryQuery query);
    Task<TranslationRecord?> FindAsync(Guid userId, Guid id);
    Task<bool> SetFavoriteAsync(Guid userId, Guid id, bool isFavorite);
}
