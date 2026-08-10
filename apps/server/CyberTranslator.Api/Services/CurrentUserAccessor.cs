using System.Security.Claims;

namespace CyberTranslator.Api.Services;

public interface ICurrentUserAccessor
{
    Guid UserId { get; }
}

public sealed class CurrentUserAccessor : ICurrentUserAccessor
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IHubUserContext _hubUserContext;

    public CurrentUserAccessor(IHttpContextAccessor httpContextAccessor, IHubUserContext hubUserContext)
    {
        _httpContextAccessor = httpContextAccessor;
        _hubUserContext = hubUserContext;
    }

    public Guid UserId
    {
        get
        {
            if (_hubUserContext.UserId != Guid.Empty)
            {
                return _hubUserContext.UserId;
            }

            var value = _httpContextAccessor.HttpContext?.User
                .FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
        }
    }
}
