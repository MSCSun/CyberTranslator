using System.Buffers.Binary;
using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class SqlSugarUserFaceStore : IUserFaceStore
{
    private readonly ISqlSugarClient _db;

    public SqlSugarUserFaceStore(ISqlSugarClient db)
    {
        _db = db;
    }

    public async Task<UserFaceRecord?> FindByUserIdAsync(Guid userId, CancellationToken ct = default)
    {
        var entity = await _db.Queryable<UserFaceEntity>()
            .Where(x => x.UserId == userId)
            .Take(1)
            .ToListAsync();
        return entity.Count == 0 ? null : ToRecord(entity[0]);
    }

    public async Task<IReadOnlyList<UserFaceRecord>> ListAllAsync(CancellationToken ct = default)
    {
        var list = await _db.Queryable<UserFaceEntity>().ToListAsync();
        return list.Select(ToRecord).ToList();
    }

    public async Task UpsertAsync(Guid userId, float[] embedding, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(embedding);
        if (embedding.Length == 0)
        {
            throw new ArgumentException("人脸特征不能为空。", nameof(embedding));
        }

        var now = DateTime.UtcNow;
        var bytes = EncodeEmbedding(embedding);
        var existingList = await _db.Queryable<UserFaceEntity>()
            .Where(x => x.UserId == userId)
            .Take(1)
            .ToListAsync();
        var existing = existingList.FirstOrDefault();

        if (existing is null)
        {
            await _db.Insertable(new UserFaceEntity
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Embedding = bytes,
                FeatureSize = embedding.Length,
                CreatedAt = now
            }).ExecuteCommandAsync();
            return;
        }

        existing.Embedding = bytes;
        existing.FeatureSize = embedding.Length;
        existing.UpdatedAt = now;
        await _db.Updateable(existing).ExecuteCommandAsync();
    }

    public async Task<bool> DeleteByUserIdAsync(Guid userId, CancellationToken ct = default)
    {
        var rows = await _db.Deleteable<UserFaceEntity>()
            .Where(x => x.UserId == userId)
            .ExecuteCommandAsync();
        return rows > 0;
    }

    private static UserFaceRecord ToRecord(UserFaceEntity entity)
        => new(
            entity.Id,
            entity.UserId,
            DecodeEmbedding(entity.Embedding, entity.FeatureSize),
            entity.FeatureSize,
            new DateTimeOffset(DateTime.SpecifyKind(entity.CreatedAt, DateTimeKind.Utc)),
            entity.UpdatedAt is null
                ? null
                : new DateTimeOffset(DateTime.SpecifyKind(entity.UpdatedAt.Value, DateTimeKind.Utc)));

    internal static byte[] EncodeEmbedding(float[] embedding)
    {
        var bytes = new byte[embedding.Length * sizeof(float)];
        for (var i = 0; i < embedding.Length; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * sizeof(float)), embedding[i]);
        }

        return bytes;
    }

    internal static float[] DecodeEmbedding(byte[] bytes, int featureSize)
    {
        if (bytes.Length < featureSize * sizeof(float))
        {
            throw new InvalidOperationException("人脸特征数据损坏。");
        }

        var embedding = new float[featureSize];
        for (var i = 0; i < featureSize; i++)
        {
            embedding[i] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(i * sizeof(float)));
        }

        return embedding;
    }
}
