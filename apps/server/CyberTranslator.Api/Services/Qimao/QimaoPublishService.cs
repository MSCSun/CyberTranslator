using CyberTranslator.Infrastructure.Abstractions;
using System.Text.Json;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Api.Services.Fanqie;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Qimao;

public interface IQimaoPublishService
{
    Task SaveCredentialAsync(Guid userId, SaveQimaoCredentialRequest request, CancellationToken ct);
    Task<QimaoCredentialStatus> GetCredentialStatusAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<QimaoBookSummary>> ListRemoteBooksAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<QimaoCategoryItem>> ListCategoriesAsync(Guid userId, CancellationToken ct);
    Task<QimaoBookSummary> CreateRemoteBookAsync(Guid userId, CreateQimaoBookRequest request, CancellationToken ct);
    Task<QimaoBookBindingItem> BindBookAsync(Guid userId, Guid novelId, BindQimaoBookRequest request, CancellationToken ct);
    Task<QimaoBookBindingItem> BindBookManualAsync(Guid userId, Guid novelId, BindQimaoBookManualRequest request, CancellationToken ct);
    Task<QimaoBookBindingItem?> GetBindingAsync(Guid userId, Guid novelId);
    Task<IReadOnlyList<QimaoChapterRemoteItem>> SyncRemoteChaptersAsync(Guid userId, Guid novelId, CancellationToken ct);
    Task<QimaoPublishBatchResult> SubmitPublishAsync(Guid userId, Guid novelId, QimaoPublishChapterRequest request, CancellationToken ct);
    Task<IReadOnlyList<QimaoShortStorySummary>> ListRemoteShortStoriesAsync(Guid userId, CancellationToken ct);
    Task<QimaoBookBindingItem> BindShortStoryAsync(Guid userId, Guid novelId, BindQimaoShortStoryRequest request, CancellationToken ct);
    Task<QimaoPublishBatchResult> SubmitShortStoryPublishAsync(Guid userId, Guid novelId, QimaoPublishShortStoryRequest request, CancellationToken ct);
    Task<IReadOnlyList<QimaoPublishTaskItem>> ListTasksAsync(Guid userId, Guid novelId);
    Task<bool> CancelTaskAsync(Guid userId, Guid taskId);
    Task ProcessDueTasksAsync(CancellationToken ct);
    Task<QimaoPathProbeResult> ProbePathsAsync(Guid userId, CancellationToken ct);
    Task<QimaoBrowserPublishPayload> BuildBrowserPublishPayloadAsync(
        Guid userId, Guid novelId, QimaoBrowserPublishPayloadRequest request, CancellationToken ct);
    Task<QimaoBrowserPublishExportResult> ExportBrowserPublishAsync(
        Guid userId, Guid novelId, QimaoBrowserPublishPayloadRequest request, CancellationToken ct);
}

public sealed class QimaoPublishService : IQimaoPublishService
{
    private readonly IQimaoStore _store;
    private readonly INovelStore _novelStore;
    private readonly IQimaoCredentialProtector _protector;
    private readonly QimaoAuthorService _authorService;
    private readonly IQimaoPathProbeService _probe;
    private readonly INovelWritingSettingsService _writingSettings;
    private readonly QimaoOptions _options;
    private readonly ILogger<QimaoPublishService> _logger;

    public QimaoPublishService(
        IQimaoStore store,
        INovelStore novelStore,
        IQimaoCredentialProtector protector,
        QimaoAuthorService authorService,
        IQimaoPathProbeService probe,
        INovelWritingSettingsService writingSettings,
        IOptions<QimaoOptions> options,
        ILogger<QimaoPublishService> logger)
    {
        _store = store;
        _novelStore = novelStore;
        _protector = protector;
        _authorService = authorService;
        _probe = probe;
        _writingSettings = writingSettings;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SaveCredentialAsync(Guid userId, SaveQimaoCredentialRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Cookie) || string.IsNullOrWhiteSpace(request.CsrfToken))
            throw new InvalidOperationException("Cookie 与 CSRF Token 不能为空。");

        var auth = new QimaoAuth(request.Cookie.Trim(), request.CsrfToken.Trim());
        await _authorService.VerifyCredentialAsync(auth, ct);

        await _store.UpsertCredentialAsync(new QimaoCredentialEntity
        {
            UserId = userId,
            EncryptedCookie = _protector.Encrypt(auth.Cookie),
            EncryptedCsrfToken = _protector.Encrypt(auth.CsrfToken),
            ExpiresAt = request.ExpiresAt ?? DateTime.UtcNow.AddDays(_options.CredentialTtlDays),
            UpdatedAt = DateTime.UtcNow
        });
    }

    public async Task<QimaoCredentialStatus> GetCredentialStatusAsync(Guid userId, CancellationToken ct)
    {
        var cred = await _store.GetCredentialAsync(userId);
        if (cred is null)
            return new QimaoCredentialStatus(false, false, null, null);

        var expired = cred.ExpiresAt.HasValue && cred.ExpiresAt.Value <= DateTime.UtcNow;
        if (!expired)
        {
            try
            {
                await _authorService.VerifyCredentialAsync(await LoadAuthAsync(cred), ct);
            }
            catch (QimaoApiException)
            {
                expired = true;
            }
        }

        return new QimaoCredentialStatus(true, expired, cred.ExpiresAt, cred.UpdatedAt);
    }

    public async Task<IReadOnlyList<QimaoBookSummary>> ListRemoteBooksAsync(Guid userId, CancellationToken ct)
    {
        var auth = await RequireAuthAsync(userId);
        var books = await _authorService.ListBooksAsync(auth, ct);
        return books.Select(b => new QimaoBookSummary(
            b.BookId, b.BookName, b.WordCount, b.ReadCount, b.CreationStatus)).ToList();
    }

    public async Task<IReadOnlyList<QimaoCategoryItem>> ListCategoriesAsync(Guid userId, CancellationToken ct)
    {
        var auth = await RequireAuthAsync(userId);
        var categories = await _authorService.ListCategoriesAsync(auth, ct);
        return categories.Select(c => new QimaoCategoryItem(c.CategoryId, c.Name)).ToList();
    }

    public async Task<QimaoBookSummary> CreateRemoteBookAsync(Guid userId, CreateQimaoBookRequest request, CancellationToken ct)
    {
        var auth = await RequireAuthAsync(userId);
        var categories = await _authorService.ListCategoriesAsync(auth, ct);
        var categoryId = request.CategoryId ?? categories.FirstOrDefault()?.CategoryId
            ?? throw new InvalidOperationException("无法获取七猫分类，请手动指定 categoryId。");

        var bookId = await _authorService.CreateBookAsync(auth, request.Title.Trim(), categoryId, request.Gender ?? 0, ct);
        var created = await _authorService.GetBookAsync(auth, bookId, ct);
        return new QimaoBookSummary(
            bookId,
            created?.BookName ?? request.Title,
            created?.WordCount,
            created?.ReadCount,
            created?.CreationStatus);
    }

    public async Task<QimaoBookBindingItem> BindBookAsync(Guid userId, Guid novelId, BindQimaoBookRequest request, CancellationToken ct)
    {
        var novel = await _novelStore.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var auth = await RequireAuthAsync(userId);
        var remote = await _authorService.GetBookAsync(auth, request.QimaoBookId)
            ?? throw new InvalidOperationException("七猫账号下找不到该作品。");

        var draft = await _authorService.NewDraftAsync(auth, request.QimaoBookId, ct: ct);

        var existing = await _store.GetBindingByNovelIdAsync(userId, novelId);
        var entity = existing ?? new QimaoBookBindingEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            NovelId = novelId,
            CreatedAt = DateTime.UtcNow
        };

        entity.QimaoBookId = request.QimaoBookId;
        entity.QimaoBookName = request.QimaoBookName ?? remote.BookName ?? novel.Title;
        entity.DefaultVolumeId = draft.VolumeId;
        entity.DefaultVolumeName = draft.VolumeName;
        entity.ContentKind = 0;
        entity.UpdatedAt = DateTime.UtcNow;
        await _store.UpsertBindingAsync(entity);
        return ToBindingItem(entity);
    }

    public async Task<QimaoBookBindingItem> BindBookManualAsync(
        Guid userId, Guid novelId, BindQimaoBookManualRequest request, CancellationToken ct)
    {
        var novel = await _novelStore.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        if (string.IsNullOrWhiteSpace(request.QimaoBookName))
            throw new InvalidOperationException("请填写七猫作品名称。");

        var bookId = string.IsNullOrWhiteSpace(request.QimaoBookId)
            ? $"manual-{novelId:N}"[..Math.Min(64, $"manual-{novelId:N}".Length)]
            : request.QimaoBookId.Trim();

        var existing = await _store.GetBindingByNovelIdAsync(userId, novelId);
        var entity = existing ?? new QimaoBookBindingEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            NovelId = novelId,
            CreatedAt = DateTime.UtcNow
        };

        entity.QimaoBookId = bookId;
        entity.QimaoBookName = request.QimaoBookName.Trim();
        entity.ContentKind = novel.FictionFormat == 1 ? 1 : 0;
        entity.UpdatedAt = DateTime.UtcNow;
        await _store.UpsertBindingAsync(entity);
        return ToBindingItem(entity);
    }

    public async Task<QimaoBookBindingItem?> GetBindingAsync(Guid userId, Guid novelId)
    {
        var binding = await _store.GetBindingByNovelIdAsync(userId, novelId);
        return binding is null ? null : ToBindingItem(binding);
    }

    public async Task<IReadOnlyList<QimaoChapterRemoteItem>> SyncRemoteChaptersAsync(
        Guid userId, Guid novelId, CancellationToken ct)
    {
        var binding = await RequireBindingAsync(userId, novelId);
        var auth = await RequireAuthAsync(userId);
        var volumeId = binding.DefaultVolumeId
            ?? (await _authorService.ListVolumesAsync(auth, binding.QimaoBookId, ct)).FirstOrDefault()?.VolumeId
            ?? throw new InvalidOperationException("无法获取七猫分卷信息。");

        var chapters = await _authorService.ListChaptersAsync(auth, binding.QimaoBookId, volumeId, ct);
        binding.LastSyncedAt = DateTime.UtcNow;
        binding.UpdatedAt = DateTime.UtcNow;
        await _store.UpsertBindingAsync(binding);

        return chapters.Select(ch => new QimaoChapterRemoteItem(ch.ItemId, ch.Title, ch.Status, ch.PublishTime)).ToList();
    }

    public async Task<QimaoPublishBatchResult> SubmitPublishAsync(
        Guid userId, Guid novelId, QimaoPublishChapterRequest request, CancellationToken ct)
    {
        var mode = NormalizeMode(request.Mode);
        if (mode != "draft")
            throw new InvalidOperationException("七猫发布当前仅支持草稿模式。");

        var binding = await RequireBindingAsync(userId, novelId);
        var chapters = (await _novelStore.GetChaptersAsync(novelId))
            .Where(c => request.ChapterIds.Contains(c.Id))
            .OrderBy(c => c.ChapterNumber)
            .ToList();

        if (chapters.Count == 0)
            throw new InvalidOperationException("未选择有效章节。");

        if (chapters.Any(c => c.Status < 1))
            throw new InvalidOperationException("仅可上传已生成正文的章节。");

        var allowRepublish = request.AllowRepublish;
        foreach (var chapter in chapters)
        {
            if (!allowRepublish && await _store.HasSuccessfulTaskAsync(userId, novelId, chapter.Id))
                throw new InvalidOperationException(
                    $"第{chapter.ChapterNumber}章已成功上传过。如需更新，请勾选允许重新发布。");
            if (await _store.HasActiveTaskAsync(userId, novelId, chapter.Id))
                throw new InvalidOperationException($"第{chapter.ChapterNumber}章已有待执行发布任务。");
        }

        var createdTasks = new List<QimaoPublishTaskEntity>();
        foreach (var chapter in chapters)
        {
            var task = new QimaoPublishTaskEntity
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                NovelId = novelId,
                ChapterId = chapter.Id,
                ChapterNumber = chapter.ChapterNumber,
                QimaoBookId = binding.QimaoBookId,
                Mode = "draft",
                Status = 0,
                ScheduledUploadAt = DateTime.UtcNow,
                ChapterTitle = FanqieContentFormatter.BuildChapterTitle(chapter.ChapterNumber, chapter.Title),
                CreatedAt = DateTime.UtcNow
            };
            await _store.AddTaskAsync(task);
            createdTasks.Add(task);
        }

        foreach (var task in createdTasks)
            await ExecuteTaskAsync(task, ct);

        return new QimaoPublishBatchResult(createdTasks.Count, createdTasks.Select(ToTaskItem).ToList());
    }

    public async Task<IReadOnlyList<QimaoShortStorySummary>> ListRemoteShortStoriesAsync(Guid userId, CancellationToken ct)
    {
        var auth = await RequireAuthAsync(userId);
        try
        {
            var stories = await _authorService.ListShortStoriesAsync(auth, ct);
            return stories.Select(s => new QimaoShortStorySummary(s.StoryId, s.Title, s.WordCount)).ToList();
        }
        catch (QimaoApiException ex)
        {
            throw new InvalidOperationException(
                $"拉取七猫短篇列表失败（{ex.Path}）：{ex.Message}。请在 appsettings Qimao:ShortStoryListPath 中更新抓包路径。", ex);
        }
    }

    public async Task<QimaoBookBindingItem> BindShortStoryAsync(
        Guid userId, Guid novelId, BindQimaoShortStoryRequest request, CancellationToken ct)
    {
        var novel = await _novelStore.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        if (novel.FictionFormat != 1)
            throw new InvalidOperationException("仅短篇小说可绑定七猫短篇。");

        var auth = await RequireAuthAsync(userId);
        string storyId;
        string? storyName;

        if (!string.IsNullOrWhiteSpace(request.QimaoStoryId))
        {
            storyId = ParseShortStoryIdFromInput(request.QimaoStoryId);
            storyName = request.QimaoStoryName ?? novel.Title;
        }
        else
        {
            var title = request.CreateTitle?.Trim() ?? novel.Title;
            try
            {
                storyId = await _authorService.CreateShortStoryAsync(
                    auth, title, novel.UserDescription, request.Gender ?? novel.AudienceGender, request.CategoryId, ct);
            }
            catch (QimaoApiException ex)
            {
                throw new InvalidOperationException(
                    $"创建七猫短篇失败（{ex.Path}）：{ex.Message}。请在 appsettings Qimao:ShortStoryCreatePath 中更新抓包路径。", ex);
            }
            storyName = title;
        }

        var existing = await _store.GetBindingByNovelIdAsync(userId, novelId);
        var entity = existing ?? new QimaoBookBindingEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            NovelId = novelId,
            CreatedAt = DateTime.UtcNow
        };

        entity.QimaoBookId = storyId;
        entity.QimaoBookName = storyName;
        entity.ContentKind = 1;
        entity.DefaultVolumeId = null;
        entity.DefaultVolumeName = null;
        entity.UpdatedAt = DateTime.UtcNow;
        await _store.UpsertBindingAsync(entity);
        return ToBindingItem(entity);
    }

    public async Task<QimaoPublishBatchResult> SubmitShortStoryPublishAsync(
        Guid userId, Guid novelId, QimaoPublishShortStoryRequest request, CancellationToken ct)
    {
        var binding = await RequireBindingAsync(userId, novelId);
        if (binding.ContentKind != 1)
            throw new InvalidOperationException("当前绑定不是七猫短篇，请重新绑定。");

        var chapters = await _novelStore.GetChaptersAsync(novelId);
        var chapter = chapters.OrderBy(c => c.ChapterNumber).FirstOrDefault()
            ?? throw new InvalidOperationException("短篇正文章节不存在。");
        if (chapter.Status < 1)
            throw new InvalidOperationException("请先生成短篇正文。");

        if (await _store.HasActiveTaskAsync(userId, novelId, chapter.Id))
            throw new InvalidOperationException("已有进行中的短篇发布任务。");

        var novel = await _novelStore.FindByIdAsync(userId, novelId);
        var task = new QimaoPublishTaskEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            NovelId = novelId,
            ChapterId = chapter.Id,
            ChapterNumber = chapter.ChapterNumber,
            QimaoBookId = binding.QimaoBookId,
            Mode = "draft",
            Status = 0,
            ScheduledUploadAt = DateTime.UtcNow,
            ChapterTitle = novel?.Title ?? chapter.Title,
            CreatedAt = DateTime.UtcNow
        };
        await _store.AddTaskAsync(task);
        await ExecuteTaskAsync(task, ct);
        return new QimaoPublishBatchResult(1, [ToTaskItem(task)]);
    }

    public async Task<IReadOnlyList<QimaoPublishTaskItem>> ListTasksAsync(Guid userId, Guid novelId)
    {
        var tasks = await _store.ListTasksByNovelIdAsync(userId, novelId);
        return tasks.Select(ToTaskItem).ToList();
    }

    public async Task<bool> CancelTaskAsync(Guid userId, Guid taskId)
    {
        var task = await _store.GetTaskAsync(userId, taskId);
        if (task is null || task.Status != 0) return false;
        task.Status = 4;
        task.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateTaskAsync(task);
        return true;
    }

    public async Task ProcessDueTasksAsync(CancellationToken ct)
    {
        var dueTasks = await _store.ListDueTasksAsync(DateTime.UtcNow);
        foreach (var task in dueTasks)
        {
            try
            {
                await ExecuteTaskAsync(task, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Qimao publish task failed taskId={TaskId}", task.Id);
            }
        }
    }

    public Task<QimaoPathProbeResult> ProbePathsAsync(Guid userId, CancellationToken ct)
        => _probe.ProbeAsync(userId, ct);

    public async Task<QimaoBrowserPublishPayload> BuildBrowserPublishPayloadAsync(
        Guid userId, Guid novelId, QimaoBrowserPublishPayloadRequest request, CancellationToken ct)
    {
        var novel = await _novelStore.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var binding = await _store.GetBindingByNovelIdAsync(userId, novelId);
        var chapters = (await _novelStore.GetChaptersAsync(novelId))
            .Where(c => request.ChapterIds.Contains(c.Id))
            .OrderBy(c => c.ChapterNumber)
            .ToList();

        if (chapters.Count == 0)
            throw new InvalidOperationException("未选择有效章节。");

        if (chapters.Any(c => c.Status < 1))
            throw new InvalidOperationException("仅可发布已生成正文的章节。");

        var items = new List<QimaoBrowserPublishChapterItem>();
        foreach (var chapter in chapters)
        {
            var contentEntity = await _novelStore.GetContentAsync(novelId, chapter.Id)
                ?? throw new InvalidOperationException($"第{chapter.ChapterNumber}章正文不存在。");
            var plain = contentEntity.Content ?? string.Empty;
            if (string.IsNullOrWhiteSpace(plain))
                throw new InvalidOperationException($"第{chapter.ChapterNumber}章正文为空。");

            var title = binding?.ContentKind == 1
                ? (novel.Title ?? chapter.Title ?? "短篇")
                : FanqieContentFormatter.BuildChapterTitle(chapter.ChapterNumber, chapter.Title);

            items.Add(new QimaoBrowserPublishChapterItem(
                chapter.Id,
                chapter.ChapterNumber,
                title,
                plain,
                FanqieContentFormatter.CountWords(plain)));
        }

        var settings = _writingSettings.GetSettings();
        var payloadDir = settings.QimaoBrowserPublishPayloadDirectory
            ?? settings.DefaultQimaoBrowserPublishPayloadDirectoryHint;
        var toolDir = settings.QimaoBrowserPublishToolDirectory
            ?? settings.DefaultQimaoBrowserPublishToolDirectoryHint;
        var hint =
            $"JSON 将保存到写作配置中的载荷目录（默认 {payloadDir}）。在工具目录（默认 {toolDir}）执行 npm run login 与 npm run publish -- --payload <json路径>。";
        return new QimaoBrowserPublishPayload(
            novelId,
            novel.Title,
            novel.FictionFormat,
            binding?.QimaoBookId,
            binding?.QimaoBookName ?? novel.Title,
            binding?.ContentKind ?? (novel.FictionFormat == 1 ? 1 : 0),
            items,
            hint);
    }

    public async Task<QimaoBrowserPublishExportResult> ExportBrowserPublishAsync(
        Guid userId, Guid novelId, QimaoBrowserPublishPayloadRequest request, CancellationToken ct)
    {
        var payload = await BuildBrowserPublishPayloadAsync(userId, novelId, request, ct);
        var payloadDir = _writingSettings.ResolveQimaoBrowserPublishPayloadDirectory();
        var toolDir = _writingSettings.ResolveQimaoBrowserPublishToolDirectory();

        var stamp = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH-mm-ss");
        var fileName = $"qimao-publish-{novelId.ToString()[..8]}-{stamp}.json";
        var savedPath = Path.Combine(payloadDir, fileName);

        var json = JsonSerializer.Serialize(payload, BrowserPublishJsonOptions);
        await File.WriteAllTextAsync(savedPath, json, ct);

        var command = BuildBrowserPublishCommand(toolDir, savedPath);
        return new QimaoBrowserPublishExportResult(payload, fileName, savedPath, command);
    }

    private static readonly JsonSerializerOptions BrowserPublishJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    internal static string BuildBrowserPublishCommand(string toolDir, string payloadPath)
        => $"cd \"{toolDir}\"\nnpm install\nnpm run login\nnpm run publish -- --payload \"{payloadPath}\"";

    internal async Task ExecuteTaskAsync(QimaoPublishTaskEntity task, CancellationToken ct)
    {
        if (task.Status is 2 or 4) return;

        task.Status = 1;
        task.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateTaskAsync(task);

        try
        {
            var binding = await _store.GetBindingByNovelIdAsync(task.UserId, task.NovelId)
                ?? throw new InvalidOperationException("未绑定七猫作品。");
            var auth = await RequireAuthAsync(task.UserId);
            var contentEntity = await _novelStore.GetContentAsync(task.NovelId, task.ChapterId)
                ?? throw new InvalidOperationException("章节正文不存在。");
            var chapter = (await _novelStore.GetChaptersAsync(task.NovelId))
                .FirstOrDefault(c => c.Id == task.ChapterId)
                ?? throw new InvalidOperationException("章节不存在。");

            var novel = await _novelStore.FindByIdAsync(task.UserId, task.NovelId);
            var title = binding.ContentKind == 1
                ? (novel?.Title ?? chapter.Title ?? "短篇")
                : FanqieContentFormatter.BuildChapterTitle(chapter.ChapterNumber, chapter.Title);
            var html = FanqieContentFormatter.ToChapterHtml(contentEntity.Content ?? string.Empty);
            task.ChapterTitle = title;
            task.WordCount = FanqieContentFormatter.CountWords(contentEntity.Content ?? string.Empty);

            if (binding.ContentKind == 1)
            {
                var itemId = await _authorService.SaveShortStoryContentAsync(
                    auth, binding.QimaoBookId, title, html, ct);
                task.QimaoItemId = itemId;
            }
            else
            {
                var draft = await _authorService.NewDraftAsync(auth, binding.QimaoBookId, ct: ct);
                if (!string.IsNullOrWhiteSpace(binding.DefaultVolumeId))
                {
                    draft = draft with
                    {
                        VolumeId = binding.DefaultVolumeId!,
                        VolumeName = binding.DefaultVolumeName ?? draft.VolumeName
                    };
                }

                await _authorService.SaveDraftContentAsync(auth, binding.QimaoBookId, draft, title, html, ct);
                task.QimaoItemId = draft.ItemId;
            }

            task.Status = 2;
            task.LastError = null;
            task.CompletedAt = DateTime.UtcNow;
        }
        catch (Exception ex)
        {
            task.RetryCount += 1;
            task.LastError = ex.Message;
            if (task.RetryCount >= _options.MaxRetryCount)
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

    private async Task<QimaoAuth> RequireAuthAsync(Guid userId)
    {
        var cred = await _store.GetCredentialAsync(userId)
            ?? throw new InvalidOperationException("尚未配置七猫凭证，请先在写作配置中绑定 Cookie。");
        if (cred.ExpiresAt.HasValue && cred.ExpiresAt.Value <= DateTime.UtcNow)
            throw new InvalidOperationException("七猫凭证已过期，请重新更新 Cookie。");
        return await LoadAuthAsync(cred);
    }

    private Task<QimaoAuth> LoadAuthAsync(QimaoCredentialEntity cred)
        => Task.FromResult(new QimaoAuth(
            _protector.Decrypt(cred.EncryptedCookie),
            _protector.Decrypt(cred.EncryptedCsrfToken)));

    private async Task<QimaoBookBindingEntity> RequireBindingAsync(Guid userId, Guid novelId)
        => await _store.GetBindingByNovelIdAsync(userId, novelId)
           ?? throw new InvalidOperationException("请先将本书绑定到七猫作品。");

    private static string NormalizeMode(string? mode)
        => string.Equals(mode?.Trim(), "draft", StringComparison.OrdinalIgnoreCase) ? "draft" : "draft";

    private static QimaoBookBindingItem ToBindingItem(QimaoBookBindingEntity entity) => new(
        entity.Id, entity.NovelId, entity.QimaoBookId, entity.QimaoBookName,
        entity.DefaultVolumeId, entity.DefaultVolumeName, entity.ContentKind, entity.CreatedAt, entity.LastSyncedAt);

    private static QimaoPublishTaskItem ToTaskItem(QimaoPublishTaskEntity entity) => new(
        entity.Id, entity.ChapterId, entity.ChapterNumber, entity.ChapterTitle, entity.Mode, entity.Status,
        entity.ScheduledUploadAt, entity.QimaoItemId, entity.WordCount,
        entity.LastError, entity.RetryCount, entity.CreatedAt, entity.CompletedAt);

    internal static string ParseShortStoryIdFromInput(string input)
    {
        var trimmed = input.Trim();
        var patterns = new[]
        {
            @"editor/(\d+)",
            @"short-story/(\d+)",
            @"story/(\d+)",
            @"publish-short/(\d+)"
        };
        foreach (var pattern in patterns)
        {
            var match = System.Text.RegularExpressions.Regex.Match(trimmed, pattern,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (match.Success) return match.Groups[1].Value;
        }
        return trimmed;
    }
}
