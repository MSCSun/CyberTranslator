using CyberTranslator.Infrastructure.Abstractions;
using System.Text.Json;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Infrastructure.Persistence;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Api.Services.Fanqie;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Publish;

public interface IPublishPlatformService
{
    Task SaveWeChatCredentialAsync(Guid userId, SaveWeChatMpCredentialRequest request, CancellationToken ct);
    Task<IReadOnlyList<PublishPlatformCredentialStatus>> ListCredentialStatusAsync(Guid userId, CancellationToken ct);
    Task<PublishPlatformBindingEntity?> BindAsync(
        Guid userId, Guid novelId, string platform, BindPublishPlatformRequest request, CancellationToken ct);
    Task<PublishPlatformBatchResult> SubmitPublishAsync(
        Guid userId, Guid novelId, string platform, SubmitPlatformPublishRequest request,
        DateTime? scheduledAt, CancellationToken ct);
    Task<IReadOnlyList<PublishPlatformTaskItem>> ListTasksAsync(
        Guid userId, Guid novelId, string? platform, CancellationToken ct);
    Task ProcessDueTasksAsync(CancellationToken ct);
}

public sealed class PublishPlatformService : IPublishPlatformService
{
    public const string PlatformWeChat = "wechat_mp";
    public const string PlatformFanqie = "fanqie";

    private readonly IPublishPlatformStore _store;
    private readonly INovelStore _novelStore;
    private readonly IFanqieCredentialProtector _protector;
    private readonly IFanqiePublishService _fanqiePublish;
    private readonly IEnumerable<IShortStoryPublishPlatform> _platforms;
    private readonly FanqieOptions _fanqieOptions;

    public PublishPlatformService(
        IPublishPlatformStore store,
        INovelStore novelStore,
        IFanqieCredentialProtector protector,
        IFanqiePublishService fanqiePublish,
        IEnumerable<IShortStoryPublishPlatform> platforms,
        IOptions<FanqieOptions> fanqieOptions)
    {
        _store = store;
        _novelStore = novelStore;
        _protector = protector;
        _fanqiePublish = fanqiePublish;
        _platforms = platforms;
        _fanqieOptions = fanqieOptions.Value;
    }

    public async Task SaveWeChatCredentialAsync(Guid userId, SaveWeChatMpCredentialRequest request, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(new
        {
            appId = request.AppId.Trim(),
            appSecret = request.AppSecret.Trim(),
            authorName = request.AuthorName,
            defaultThumbMediaId = request.DefaultThumbMediaId
        });
        await _store.UpsertCredentialAsync(new PublishPlatformCredentialEntity
        {
            UserId = userId,
            Platform = PlatformWeChat,
            EncryptedSecretsJson = _protector.Encrypt(json),
            ExpiresAt = DateTime.UtcNow.AddDays(_fanqieOptions.CredentialTtlDays),
            UpdatedAt = DateTime.UtcNow
        });
    }

    public async Task<IReadOnlyList<PublishPlatformCredentialStatus>> ListCredentialStatusAsync(
        Guid userId, CancellationToken ct)
    {
        var platforms = new[] { PlatformWeChat };
        var result = new List<PublishPlatformCredentialStatus>();
        foreach (var p in platforms)
        {
            var cred = await _store.GetCredentialAsync(userId, p);
            result.Add(new PublishPlatformCredentialStatus(
                p,
                cred is not null,
                cred?.ExpiresAt is not null && cred.ExpiresAt <= DateTime.UtcNow,
                cred?.ExpiresAt,
                cred?.UpdatedAt,
                "需 AppId + AppSecret"));
        }
        return result;
    }

    public async Task<PublishPlatformBindingEntity?> BindAsync(
        Guid userId, Guid novelId, string platform, BindPublishPlatformRequest request, CancellationToken ct)
    {
        var novel = await _novelStore.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说不存在。");
        if (novel.FictionFormat != 1)
            throw new InvalidOperationException("仅短篇可绑定发布平台。");

        var entity = new PublishPlatformBindingEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            NovelId = novelId,
            Platform = platform,
            RemoteId = request.RemoteId.Trim(),
            RemoteName = request.RemoteName,
            RemoteMetaJson = request.RemoteMetaJson,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await _store.UpsertBindingAsync(entity);
        return entity;
    }

    public async Task<PublishPlatformBatchResult> SubmitPublishAsync(
        Guid userId, Guid novelId, string platform, SubmitPlatformPublishRequest request,
        DateTime? scheduledAt, CancellationToken ct)
    {
        if (string.Equals(platform, PlatformFanqie, StringComparison.OrdinalIgnoreCase))
        {
            var fanqieResult = await _fanqiePublish.SubmitShortStoryPublishAsync(
                userId, novelId, new FanqiePublishShortStoryRequest(NormalizeMode(request.Mode)), ct);
            var mapped = fanqieResult.Tasks.Select(t => new PublishPlatformTaskItem(
                t.Id, PlatformFanqie, t.Mode, t.Status, t.ChapterTitle, t.FanqieItemId,
                t.WordCount, t.LastError, t.RetryCount, t.ScheduledUploadAt,
                t.CreatedAt, t.CompletedAt)).ToList();
            return new PublishPlatformBatchResult(mapped.Count, mapped);
        }

        var novel = await _novelStore.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说不存在。");
        var chapters = await _novelStore.GetChaptersAsync(novelId);
        var chapter = chapters.OrderBy(c => c.ChapterNumber).FirstOrDefault()
            ?? throw new InvalidOperationException("章节不存在。");
        if (chapter.Status < 1) throw new InvalidOperationException("请先生成正文。");

        if (await _store.HasActiveTaskAsync(userId, novelId, platform, chapter.Id))
            throw new InvalidOperationException("已有进行中的发布任务。");

        var mode = IsDraftOnlyPlatform(platform) ? "draft" : NormalizeMode(request.Mode);

        var task = new PublishPlatformTaskEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            NovelId = novelId,
            ChapterId = chapter.Id,
            Platform = platform,
            Mode = mode,
            Status = 0,
            ScheduledUploadAt = scheduledAt ?? DateTime.UtcNow,
            ChapterTitle = novel.Title,
            CreatedAt = DateTime.UtcNow
        };
        await _store.AddTaskAsync(task);
        if (task.ScheduledUploadAt <= DateTime.UtcNow.AddSeconds(5))
            await ExecuteTaskAsync(task, ct);
        return new PublishPlatformBatchResult(1, [ToTaskItem(task)]);
    }

    public async Task<IReadOnlyList<PublishPlatformTaskItem>> ListTasksAsync(
        Guid userId, Guid novelId, string? platform, CancellationToken ct)
    {
        var tasks = await _store.ListTasksByNovelAsync(userId, novelId, platform);
        return tasks.Select(ToTaskItem).ToList();
    }

    public async Task ProcessDueTasksAsync(CancellationToken ct)
    {
        var due = await _store.ListDueTasksAsync(DateTime.UtcNow);
        foreach (var task in due)
        {
            if (ct.IsCancellationRequested) break;
            await ExecuteTaskAsync(task, ct);
        }
    }

    internal async Task ExecuteTaskAsync(PublishPlatformTaskEntity task, CancellationToken ct)
    {
        if (task.Status is 2 or 4) return;
        task.Status = 1;
        task.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateTaskAsync(task);

        try
        {
            var novel = await _novelStore.FindByIdAsync(task.UserId, task.NovelId)
                ?? throw new InvalidOperationException("小说不存在。");
            var contentEntity = await _novelStore.GetContentAsync(task.NovelId, task.ChapterId)
                ?? throw new InvalidOperationException("正文不存在。");
            var plain = PublishContentFormatter.ToPlainText(contentEntity.Content ?? string.Empty);
            var html = task.Platform switch
            {
                PlatformWeChat => PublishContentFormatter.ToWeChatHtml(plain),
                _ => PublishContentFormatter.ToFanqieHtml(plain)
            };
            task.WordCount = FanqieContentFormatter.CountWords(plain);

            var binding = await _store.GetBindingAsync(task.UserId, task.NovelId, task.Platform);
            var ctx = new PublishContext(
                task.UserId, task.NovelId, task.ChapterId,
                task.ChapterTitle ?? novel.Title, plain, html, task.Mode,
                binding is null ? null : new PublishPlatformBindingInfo(
                    binding.RemoteId, binding.RemoteName, binding.RemoteMetaJson));

            var platform = _platforms.FirstOrDefault(p =>
                string.Equals(p.PlatformKey, task.Platform, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"未注册发布平台：{task.Platform}");

            var result = await platform.PublishAsync(ctx, ct);
            task.RemoteItemId = result.RemoteItemId;
            task.Status = 2;
            task.CompletedAt = DateTime.UtcNow;
            task.LastError = result.Message;
        }
        catch (Exception ex)
        {
            task.RetryCount++;
            task.LastError = ex.Message;
            if (task.RetryCount >= _fanqieOptions.MaxRetryCount)
            {
                task.Status = 3;
                task.CompletedAt = DateTime.UtcNow;
            }
            else
            {
                task.Status = 0;
                task.ScheduledUploadAt = DateTime.UtcNow.AddMinutes(Math.Pow(2, task.RetryCount));
            }
        }

        task.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateTaskAsync(task);
    }

    private static bool IsDraftOnlyPlatform(string platform)
        => string.Equals(platform, PlatformWeChat, StringComparison.OrdinalIgnoreCase);

    private static PublishPlatformTaskItem ToTaskItem(PublishPlatformTaskEntity e) => new(
        e.Id, e.Platform, e.Mode, e.Status, e.ChapterTitle, e.RemoteItemId,
        e.WordCount, e.LastError, e.RetryCount, e.ScheduledUploadAt, e.CreatedAt, e.CompletedAt);

    private static string NormalizeMode(string? mode) => mode?.Trim().ToLowerInvariant() switch
    {
        "immediate" or "publish" or "now" => "immediate",
        _ => "draft"
    };
}
