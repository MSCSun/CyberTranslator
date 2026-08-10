namespace CyberTranslator.Api.Models;

public sealed record OperationLogWriteRequest(
    Guid? UserId,
    string? UserDisplay,
    string? UserEmail,
    string OperationContent,
    bool IsSuccess,
    string? ResultDetail = null,
    string? Module = null,
    string? HttpMethod = null,
    string? RequestPath = null,
    string? IpAddress = null);

public sealed record OperationLogItem(
    Guid Id,
    Guid? UserId,
    string UserDisplay,
    string? UserEmail,
    string OperationContent,
    string Result,
    string? ResultDetail,
    string? Module,
    string? HttpMethod,
    string? RequestPath,
    string? IpAddress,
    DateTime CreatedAt);

public sealed record PagedOperationLogsResponse(
    IReadOnlyList<OperationLogItem> Items,
    int Page,
    int PageSize,
    int Total);
