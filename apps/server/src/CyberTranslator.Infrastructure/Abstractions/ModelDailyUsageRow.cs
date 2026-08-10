namespace CyberTranslator.Infrastructure.Abstractions;

public sealed record ModelDailyUsageRow(
    DateOnly Date,
    int RequestCount,
    int TokensIn,
    int TokensOut,
    int SuccessCount,
    int FailCount);
