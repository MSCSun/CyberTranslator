namespace CyberTranslator.Infrastructure.Abstractions;

public sealed record ModelPurposeUsageRow(
    string Purpose,
    int RequestCount,
    int TokensIn,
    int TokensOut);
