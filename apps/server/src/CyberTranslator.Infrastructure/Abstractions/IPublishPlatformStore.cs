using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface IPublishPlatformStore
{
    Task UpsertCredentialAsync(PublishPlatformCredentialEntity entity);
    Task<PublishPlatformCredentialEntity?> GetCredentialAsync(Guid userId, string platform);
    Task UpsertBindingAsync(PublishPlatformBindingEntity entity);
    Task<PublishPlatformBindingEntity?> GetBindingAsync(Guid userId, Guid novelId, string platform);
    Task AddTaskAsync(PublishPlatformTaskEntity entity);
    Task UpdateTaskAsync(PublishPlatformTaskEntity entity);
    Task<PublishPlatformTaskEntity?> GetTaskAsync(Guid userId, Guid taskId);
    Task<IReadOnlyList<PublishPlatformTaskEntity>> ListTasksByNovelAsync(Guid userId, Guid novelId, string? platform = null);
    Task<IReadOnlyList<PublishPlatformTaskEntity>> ListDueTasksAsync(DateTime utcNow, int take = 20);
    Task<bool> HasActiveTaskAsync(Guid userId, Guid novelId, string platform, Guid chapterId);
}
