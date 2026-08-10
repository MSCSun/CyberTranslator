using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;
using SqlSugar;

namespace CyberTranslator.Api.Services;

public interface IOperationLogService
{
    Task WriteAsync(OperationLogWriteRequest request, CancellationToken ct = default);
    Task<PagedOperationLogsResponse> ListAsync(
        int page,
        int pageSize,
        string? keyword,
        string? module,
        string? result,
        CancellationToken ct = default);
}

public sealed class OperationLogService : IOperationLogService
{
    private readonly ISqlSugarClient _db;

    public OperationLogService(ISqlSugarClient db)
    {
        _db = db;
    }

    public async Task WriteAsync(OperationLogWriteRequest request, CancellationToken ct = default)
    {
        _ = ct;
        var entity = new SystemOperationLogEntity
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            UserDisplay = Truncate(request.UserDisplay, 120) ?? "未知用户",
            UserEmail = Truncate(request.UserEmail, 256),
            OperationContent = Truncate(request.OperationContent, 500) ?? "未知操作",
            Result = request.IsSuccess ? "成功" : "失败",
            ResultDetail = Truncate(request.ResultDetail, 500),
            Module = Truncate(request.Module, 50),
            HttpMethod = Truncate(request.HttpMethod, 16),
            RequestPath = Truncate(request.RequestPath, 300),
            IpAddress = Truncate(request.IpAddress, 64),
            CreatedAt = DateTime.UtcNow
        };

        await _db.Insertable(entity).ExecuteCommandAsync();
    }

    public async Task<PagedOperationLogsResponse> ListAsync(
        int page,
        int pageSize,
        string? keyword,
        string? module,
        string? result,
        CancellationToken ct = default)
    {
        _ = ct;
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Queryable<SystemOperationLogEntity>();
        if (!string.IsNullOrWhiteSpace(module))
        {
            query = query.Where(x => x.Module == module.Trim());
        }

        if (!string.IsNullOrWhiteSpace(result))
        {
            var normalized = result.Trim();
            if (normalized is "成功" or "success")
            {
                query = query.Where(x => x.Result == "成功");
            }
            else if (normalized is "失败" or "failure" or "failed")
            {
                query = query.Where(x => x.Result == "失败");
            }
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim();
            query = query.Where(x =>
                x.UserDisplay.Contains(kw)
                || x.UserEmail.Contains(kw)
                || x.OperationContent.Contains(kw)
                || x.ResultDetail.Contains(kw)
                || x.RequestPath.Contains(kw));
        }

        var total = await query.CountAsync();
        var rows = await query
            .OrderBy(x => x.CreatedAt, OrderByType.Desc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var items = rows.Select(x => new OperationLogItem(
            x.Id,
            x.UserId,
            x.UserDisplay ?? "未知用户",
            x.UserEmail,
            x.OperationContent,
            x.Result,
            x.ResultDetail,
            x.Module,
            x.HttpMethod,
            x.RequestPath,
            x.IpAddress,
            x.CreatedAt)).ToList();

        return new PagedOperationLogsResponse(items, page, pageSize, total);
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
