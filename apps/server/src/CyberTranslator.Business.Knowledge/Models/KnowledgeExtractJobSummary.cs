namespace CyberTranslator.Business.Knowledge.Models;

public sealed record KnowledgeExtractJobSummary(
    Guid Id,
    Guid SourceId,
    int Status,
    string StatusLabel,
    double Progress,
    string? CurrentStep,
    int EntityCount,
    int RelationCount,
    string? ErrorMessage,
    DateTime CreatedAt,
    DateTime? CompletedAt);
