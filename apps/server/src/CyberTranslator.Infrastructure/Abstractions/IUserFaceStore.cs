namespace CyberTranslator.Infrastructure.Abstractions;

public interface IUserFaceStore
{
    Task<UserFaceRecord?> FindByUserIdAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<UserFaceRecord>> ListAllAsync(CancellationToken ct = default);
    Task UpsertAsync(Guid userId, float[] embedding, CancellationToken ct = default);
    Task<bool> DeleteByUserIdAsync(Guid userId, CancellationToken ct = default);
}
