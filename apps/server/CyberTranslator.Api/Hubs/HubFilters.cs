using System.Security.Claims;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.SignalR;

namespace CyberTranslator.Api.Hubs;

public sealed class HubUserContextFilter : IHubFilter
{
    private readonly IHubUserContext _hubUserContext;

    public HubUserContextFilter(IHubUserContext hubUserContext)
    {
        _hubUserContext = hubUserContext;
    }

    public async ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        var previous = _hubUserContext.UserId;
        var value = invocationContext.Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(value, out var userId))
        {
            _hubUserContext.UserId = userId;
        }

        try
        {
            return await next(invocationContext);
        }
        finally
        {
            _hubUserContext.UserId = previous;
        }
    }
}

public sealed class HubExceptionFilter : IHubFilter
{
    public async ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        try
        {
            return await next(invocationContext);
        }
        catch (HubException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            var message = string.IsNullOrWhiteSpace(ex.Message)
                ? ex.GetType().Name
                : ex.Message;
            throw new HubException(message);
        }
    }
}
