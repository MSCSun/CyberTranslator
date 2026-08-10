namespace CyberTranslator.Api.Models;

public static class ExternalAgentJobStatus
{
    public const int Pending = 0;
    public const int Running = 1;
    public const int Succeeded = 2;
    public const int Failed = 3;

    public static string Label(int status) => status switch
    {
        Pending => "排队中",
        Running => "运行中",
        Succeeded => "已完成",
        Failed => "失败",
        _ => "未知"
    };
}

public sealed record ExternalAgentSettingsDto(
    string PythonPath,
    string ScriptPath,
    string CursorHome,
    string RelayExe,
    string OutputRoot,
    string CursorApiKeyMasked,
    bool HasCursorApiKey,
    string Model,
    int TimeoutSeconds,
    bool StartCursor);

public sealed record UpdateExternalAgentSettingsRequest(
    string? PythonPath,
    string? ScriptPath,
    string? CursorHome,
    string? RelayExe,
    string? OutputRoot,
    string? CursorApiKey,
    string? Model,
    int? TimeoutSeconds,
    bool? StartCursor);

public sealed record CreateExternalAgentJobRequest(string Prompt, string? Title);

public sealed record ExternalAgentJobDto(
    Guid Id,
    string? Title,
    string Prompt,
    int Status,
    string StatusLabel,
    string? ResultPath,
    string? ResultDir,
    string? ResultUrl,
    string? Error,
    DateTime CreatedAt,
    DateTime? StartedAt,
    DateTime? FinishedAt);

public sealed record ExternalAgentResultDto(
    Guid JobId,
    string? Content,
    string? ResultPath,
    string? ResultUrl);
