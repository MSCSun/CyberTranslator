using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface IShortStoryBatchStore
{
    Task<ShortStoryBatchRunEntity> CreateRunAsync(ShortStoryBatchRunEntity entity);
    Task<ShortStoryBatchRunEntity?> FindRunAsync(Guid userId, Guid id);
    Task<IReadOnlyList<ShortStoryBatchRunEntity>> ListRunsAsync(Guid userId, int page, int pageSize);
    Task UpdateRunAsync(ShortStoryBatchRunEntity entity);
    Task AddItemsAsync(IReadOnlyList<ShortStoryBatchItemEntity> items);
    Task<IReadOnlyList<ShortStoryBatchItemEntity>> ListItemsAsync(Guid batchRunId);
    Task<ShortStoryBatchItemEntity?> FindItemAsync(Guid userId, Guid itemId);
    Task UpdateItemAsync(ShortStoryBatchItemEntity entity);
    Task<IReadOnlyList<ShortStoryBatchItemEntity>> ListPendingItemsAsync(int take);
    Task<IReadOnlyList<ShortStoryBatchRunEntity>> ListRunningRunsAsync();
    Task<int> CountItemsByStatusAsync(Guid batchRunId, int status);
    Task<int> CountActiveItemsAsync(Guid batchRunId);
}
