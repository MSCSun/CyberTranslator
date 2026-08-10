using System.Security.Claims;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CyberTranslator.Api.Authorization;

public sealed class OperationLogActionFilter : IAsyncActionFilter
{
    private static readonly HashSet<string> IgnoredMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        "GET", "HEAD", "OPTIONS", "TRACE"
    };

    private readonly IServiceScopeFactory _scopeFactory;

    public OperationLogActionFilter(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        var method = http.Request.Method;
        var path = http.Request.Path.Value ?? string.Empty;

        if (ShouldSkip(method, path))
        {
            await next();
            return;
        }

        var executed = await next();
        await TryWriteLogAsync(http, method, path, executed);
    }

    private static bool ShouldSkip(string method, string path)
    {
        if (IgnoredMethods.Contains(method))
        {
            return true;
        }

        var lower = path.ToLowerInvariant();
        if (lower.StartsWith("/hubs/") || lower.Contains("/swagger"))
        {
            return true;
        }

        if (lower.StartsWith("/api/system/operation-logs"))
        {
            return true;
        }

        return false;
    }

    private async Task TryWriteLogAsync(HttpContext http, string method, string path, ActionExecutedContext executed)
    {
        try
        {
            var (statusCode, detail) = ResolveResult(executed);
            var isSuccess = statusCode is >= 200 and < 300;
            var (content, module) = OperationLogCatalog.Resolve(method, path);
            var (userId, display, email) = ResolveUser(http, executed);

            if (userId is null && !path.StartsWith("/api/auth/", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            using var scope = _scopeFactory.CreateScope();
            var logService = scope.ServiceProvider.GetRequiredService<IOperationLogService>();
            await logService.WriteAsync(new OperationLogWriteRequest(
                userId,
                display,
                email,
                content,
                isSuccess,
                detail,
                module,
                method,
                path,
                ClientInfoHelper.GetClientIp(http)));
        }
        catch
        {
            // 日志写入失败不影响业务请求
        }
    }

    private static (Guid? UserId, string? Display, string? Email) ResolveUser(
        HttpContext http,
        ActionExecutedContext executed)
    {
        var principal = http.User;
        if (principal?.Identity?.IsAuthenticated == true)
        {
            var userIdValue = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            Guid? userId = Guid.TryParse(userIdValue, out var parsed) ? parsed : null;
            var nickName = principal.FindFirstValue("nickName");
            var email = principal.FindFirstValue(ClaimTypes.Email)
                ?? principal.FindFirstValue("email");
            var display = string.IsNullOrWhiteSpace(nickName) ? email : nickName;
            return (userId, display, email);
        }

        if (executed.Result is ObjectResult { Value: AuthResponse authResponse })
        {
            return (authResponse.User.Id, authResponse.User.NickName, authResponse.User.Email);
        }

        return (null, "匿名用户", null);
    }

    private static (int StatusCode, string? Detail) ResolveResult(ActionExecutedContext executed)
    {
        if (executed.Exception is not null && !executed.ExceptionHandled)
        {
            return (500, executed.Exception.Message);
        }

        return executed.Result switch
        {
            ObjectResult objectResult => (
                objectResult.StatusCode ?? 200,
                ExtractMessage(objectResult.Value)),
            StatusCodeResult statusCodeResult => (statusCodeResult.StatusCode, null),
            EmptyResult => (204, null),
            ContentResult contentResult => (contentResult.StatusCode ?? 200, null),
            _ => (200, null)
        };
    }

    private static string? ExtractMessage(object? value)
    {
        if (value is null)
        {
            return null;
        }

        if (value.GetType().GetProperty("message")?.GetValue(value) is string message
            && !string.IsNullOrWhiteSpace(message))
        {
            return message;
        }

        return null;
    }
}
