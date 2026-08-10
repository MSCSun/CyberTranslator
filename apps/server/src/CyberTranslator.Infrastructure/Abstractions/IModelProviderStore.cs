using CyberTranslator.Infrastructure.Entities;

namespace CyberTranslator.Infrastructure.Abstractions;

/// <summary>
/// 模型供应商配置存储接口。
/// </summary>
public interface IModelProviderStore
{
    /// <summary>获取用户的所有供应商配置</summary>
    Task<List<ModelProviderEntity>> GetByUserAsync(Guid userId, string? purpose, CancellationToken ct);

    /// <summary>获取用户指定用途下启用的最高优先级供应商</summary>
    Task<ModelProviderEntity?> GetActiveAsync(Guid userId, string purpose, CancellationToken ct);

    /// <summary>获取单个供应商</summary>
    Task<ModelProviderEntity?> GetByIdAsync(Guid id, CancellationToken ct);

    /// <summary>创建供应商配置</summary>
    Task<ModelProviderEntity> CreateAsync(ModelProviderEntity entity, CancellationToken ct);

    /// <summary>更新供应商配置</summary>
    Task<ModelProviderEntity> UpdateAsync(ModelProviderEntity entity, CancellationToken ct);

    /// <summary>删除供应商配置</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken ct);

    /// <summary>创建请求日志</summary>
    Task CreateLogAsync(ModelRequestLogEntity log, CancellationToken ct);

    /// <summary>按日聚合当前用户的 AI 调用量</summary>
    Task<IReadOnlyList<ModelDailyUsageRow>> GetDailyUsageAsync(
        Guid userId, DateOnly startDate, DateOnly endDate, string? purpose, CancellationToken ct);

    /// <summary>按用途汇总当前用户近期调用</summary>
    Task<IReadOnlyList<ModelPurposeUsageRow>> GetPurposeUsageAsync(
        Guid userId, DateOnly startDate, DateOnly endDate, CancellationToken ct);
}
