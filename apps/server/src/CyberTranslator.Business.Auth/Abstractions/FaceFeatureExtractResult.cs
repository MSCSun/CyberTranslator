namespace CyberTranslator.Business.Auth.Abstractions;

public sealed record FaceFeatureExtractResult(
    float[] Embedding,
    float DetectionScore,
    float SimilarityThreshold);
