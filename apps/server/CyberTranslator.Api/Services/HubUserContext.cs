namespace CyberTranslator.Api.Services;

/// <summary>
/// SignalR Hub 调用期间注入当前用户 ID，供 <see cref="CurrentUserAccessor"/> 在 HttpContext 不可用时使用。
/// 使用 AsyncLocal 保证 Hub Filter 与后续异步调用链共享同一用户上下文。
/// </summary>
public interface IHubUserContext
{
    Guid UserId { get; set; }
}

public sealed class HubUserContext : IHubUserContext
{
    private static readonly AsyncLocal<Guid> UserIdHolder = new();

    public Guid UserId
    {
        get => UserIdHolder.Value;
        set => UserIdHolder.Value = value;
    }
}
