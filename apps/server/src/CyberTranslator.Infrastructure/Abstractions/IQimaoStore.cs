using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface IQimaoStore
{
    Task<QimaoCredentialEntity?> GetCredentialAsync(Guid userId);
    Task UpsertCredentialAsync(QimaoCredentialEntity entity);
    Task<QimaoBookBindingEntity?> GetBindingByNovelIdAsync(Guid userId, Guid novelId);
    Task UpsertBindingAsync(QimaoBookBindingEntity entity);
    Task<IReadOnlyList<QimaoPublishTaskEntity>> ListTasksByNovelIdAsync(Guid userId, Guid novelId, int limit = 100);
    Task<QimaoPublishTaskEntity?> GetTaskAsync(Guid userId, Guid taskId);
    Task AddTaskAsync(QimaoPublishTaskEntity entity);
    Task UpdateTaskAsync(QimaoPublishTaskEntity entity);
    Task<IReadOnlyList<QimaoPublishTaskEntity>> ListDueTasksAsync(DateTime utcNow, int limit = 20);
    Task<bool> HasSuccessfulTaskAsync(Guid userId, Guid novelId, Guid chapterId);
    Task<bool> HasActiveTaskAsync(Guid userId, Guid novelId, Guid chapterId);
}
