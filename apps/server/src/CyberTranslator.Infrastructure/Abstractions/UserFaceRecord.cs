namespace CyberTranslator.Infrastructure.Abstractions;

public sealed record UserFaceRecord(
    Guid Id,
    Guid UserId,
    float[] Embedding,
    int FeatureSize,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);
