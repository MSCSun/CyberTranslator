namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeJobSummary(
    Guid Id,
    Guid SpaceId,
    Guid? SourceId,
    int JobType,
    int Status,
    double Progress,
    string? CurrentStep,
    string? ErrorMessage,
    DateTime CreatedAt,
    DateTime? CompletedAt);
