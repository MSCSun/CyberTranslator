namespace CyberTranslator.Api.Services.Publish;

public sealed record PublishContext(
    Guid UserId,
    Guid NovelId,
    Guid ChapterId,
    string Title,
    string PlainText,
    string HtmlContent,
    string Mode,
    PublishPlatformBindingInfo? Binding);

public sealed record PublishPlatformBindingInfo(
    string RemoteId,
    string? RemoteName,
    string? RemoteMetaJson);

public sealed record PublishExecutionResult(
    string? RemoteItemId,
    string? Message);

public interface IShortStoryPublishPlatform
{
    string PlatformKey { get; }
    Task<PublishExecutionResult> PublishAsync(PublishContext ctx, CancellationToken ct);
}
