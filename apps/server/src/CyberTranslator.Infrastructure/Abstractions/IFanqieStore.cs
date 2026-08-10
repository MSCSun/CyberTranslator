using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface IFanqieStore
{
    Task<FanqieCredentialEntity?> GetCredentialAsync(Guid userId);
    Task UpsertCredentialAsync(FanqieCredentialEntity entity);
    Task<FanqieBookBindingEntity?> GetBindingByNovelIdAsync(Guid userId, Guid novelId);
    Task UpsertBindingAsync(FanqieBookBindingEntity entity);
    Task<IReadOnlyList<FanqiePublishTaskEntity>> ListTasksByNovelIdAsync(Guid userId, Guid novelId, int limit = 100);
    Task<FanqiePublishTaskEntity?> GetTaskAsync(Guid userId, Guid taskId);
    Task AddTaskAsync(FanqiePublishTaskEntity entity);
    Task UpdateTaskAsync(FanqiePublishTaskEntity entity);
    Task<IReadOnlyList<FanqiePublishTaskEntity>> ListDueTasksAsync(DateTime utcNow, int limit = 20);
    Task<bool> HasSuccessfulTaskAsync(Guid userId, Guid novelId, Guid chapterId);
    Task<bool> HasActiveTaskAsync(Guid userId, Guid novelId, Guid chapterId);
}
