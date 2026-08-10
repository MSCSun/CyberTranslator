namespace CyberTranslator.Business.Auth.Models;

public sealed record FaceBindResult(bool Bound, DateTimeOffset BoundAt, float DetectionScore);
