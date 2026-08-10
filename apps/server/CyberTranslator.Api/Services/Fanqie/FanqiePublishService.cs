using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Api.Services;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Fanqie;

public interface IFanqiePublishService
{
    Task SaveCredentialAsync(Guid userId, SaveFanqieCredentialRequest request, CancellationToken ct);
    Task<FanqieCredentialStatus> GetCredentialStatusAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<FanqieBookSummary>> ListRemoteBooksAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<FanqieCategoryItem>> ListCategoriesAsync(Guid userId, CancellationToken ct);
    Task<FanqieBookSummary> CreateRemoteBookAsync(Guid userId, CreateFanqieBookRequest request, CancellationToken ct);
    Task<FanqieBookBindingItem> BindBookAsync(Guid userId, Guid novelId, BindFanqieBookRequest request, CancellationToken ct);
    Task<FanqieBookBindingItem?> GetBindingAsync(Guid userId, Guid novelId);
    Task<IReadOnlyList<FanqieChapterRemoteItem>> SyncRemoteChaptersAsync(Guid userId, Guid novelId, CancellationToken ct);
    Task<FanqiePublishBatchResult> SubmitPublishAsync(Guid userId, Guid novelId, FanqiePublishChapterRequest request, CancellationToken ct);
    Task<IReadOnlyList<FanqieShortStorySummary>> ListRemoteShortStoriesAsync(Guid userId, CancellationToken ct);
    Task<FanqieBookBindingItem> BindShortStoryAsync(Guid userId, Guid novelId, BindFanqieShortStoryRequest request, CancellationToken ct);
    Task<FanqiePublishBatchResult> SubmitShortStoryPublishAsync(Guid userId, Guid novelId, FanqiePublishShortStoryRequest request, CancellationToken ct);
    Task<IReadOnlyList<FanqiePublishTaskItem>> ListTasksAsync(Guid userId, Guid novelId);
    Task<bool> CancelTaskAsync(Guid userId, Guid taskId);
    Task ProcessDueTasksAsync(CancellationToken ct);
    Task<FanqieShortStoryProbeResult> ProbeShortStoryPathsAsync(Guid userId, CancellationToken ct);
}

public sealed class FanqiePublishService : IFanqiePublishService
{
    private readonly IFanqieStore _store;
    private readonly INovelStore _novelStore;
    private readonly IFanqieCredentialProtector _protector;
    private readonly FanqieAuthorService _authorService;
    private readonly IFanqieShortStoryProbeService _shortStoryProbe;
    private readonly FanqieOptions _options;
    private readonly ILogger<FanqiePublishService> _logger;

    public FanqiePublishService(
        IFanqieStore store,
        INovelStore novelStore,
        IFanqieCredentialProtector protector,
        FanqieAuthorService authorService,
        IFanqieShortStoryProbeService shortStoryProbe,
        IOptions<FanqieOptions> options,
        ILogger<FanqiePublishService> logger)
    {
        _store = store;
        _novelStore = novelStore;
        _protector = protector;
        _authorService = authorService;
        _shortStoryProbe = shortStoryProbe;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SaveCredentialAsync(Guid userId, SaveFanqieCredentialRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Cookie) || string.IsNullOrWhiteSpace(request.CsrfToken))
            throw new InvalidOperationException("Cookie 与 CSRF Token 不能为空。");

        var auth = new FanqieAuth(request.Cookie.Trim(), request.CsrfToken.Trim());
        await _authorService.VerifyCredentialAsync(auth, ct);

        var entity = new FanqieCredentialEntity
        {
            UserId = userId,
            EncryptedCookie = _protector.Encrypt(auth.Cookie),
            EncryptedCsrfToken = _protector.Encrypt(auth.CsrfToken),
            ExpiresAt = request.ExpiresAt ?? DateTime.UtcNow.AddDays(_options.CredentialTtlDays),
            UpdatedAt = DateTime.UtcNow
        };
        await _store.UpsertCredentialAsync(entity);
    }

    public async Task<FanqieCredentialStatus> GetCredentialStatusAsync(Guid userId, CancellationToken ct)
    {
        var cred = await _store.GetCredentialAsync(userId);
        if (cred is null)
            return new FanqieCredentialStatus(false, false, null, null);

        var expired = cred.ExpiresAt.HasValue && cred.ExpiresAt.Value <= DateTime.UtcNow;
        if (!expired)
        {
            try
            {
                await _authorService.VerifyCredentialAsync(await LoadAuthAsync(cred), ct);
            }
            catch (FanqieApiException)
            {
                expired = true;
            }
        }

        return new FanqieCredentialStatus(true, expired, cred.ExpiresAt, cred.UpdatedAt);
    }

    public async Task<IReadOnlyList<FanqieBookSummary>> ListRemoteBooksAsync(Guid userId, CancellationToken ct)
    {
        var auth = await RequireAuthAsync(userId);
        var books = await _authorService.ListBooksAsync(auth, ct);
        return books.Select(b => new FanqieBookSummary(
            b.BookId, b.BookName, b.WordCount, b.ReadCount, b.CreationStatus)).ToList();
    }

    public async Task<IReadOnlyList<FanqieCategoryItem>> ListCategoriesAsync(Guid userId, CancellationToken ct)
    {
        var auth = await RequireAuthAsync(userId);
        var categories = await _authorService.ListCategoriesAsync(auth, ct);
        return categories.Select(c => new FanqieCategoryItem(c.CategoryId, c.Name)).ToList();
    }

    public async Task<FanqieBookSummary> CreateRemoteBookAsync(Guid userId, CreateFanqieBookRequest request, CancellationToken ct)
    {
        var auth = await RequireAuthAsync(userId);
        var categories = await _authorService.ListCategoriesAsync(auth, ct);
        var categoryId = request.CategoryId ?? categories.FirstOrDefault()?.CategoryId
            ?? throw new InvalidOperationException("无法获取番茄分类，请手动指定 categoryId。");

        var bookId = await _authorService.CreateBookAsync(auth, request.Title.Trim(), categoryId, request.Gender ?? 0, ct);
        var created = await _authorService.GetBookAsync(auth, bookId, ct);
        return new FanqieBookSummary(
            bookId,
            created?.BookName ?? request.Title,
            created?.WordCount,
            created?.ReadCount,
            created?.CreationStatus);
    }

    public async Task<FanqieBookBindingItem> BindBookAsync(Guid userId, Guid novelId, BindFanqieBookRequest request, CancellationToken ct)
    {
        var novel = await _novelStore.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");

        var auth = await RequireAuthAsync(userId);
        var remote = await _authorService.GetBookAsync(auth, request.FanqieBookId)
            ?? throw new InvalidOperationException("番茄账号下找不到该作品。");

        var draft = await _authorService.NewDraftAsync(auth, request.FanqieBookId, ct);

        var existing = await _store.GetBindingByNovelIdAsync(userId, novelId);
        var entity = existing ?? new FanqieBookBindingEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            NovelId = novelId,
            CreatedAt = DateTime.UtcNow
        };

        entity.FanqieBookId = request.FanqieBookId;
        entity.FanqieBookName = request.FanqieBookName ?? remote.BookName ?? novel.Title;
        entity.DefaultVolumeId = draft.VolumeId;
        entity.DefaultVolumeName = draft.VolumeName;
        entity.UpdatedAt = DateTime.UtcNow;
        await _store.UpsertBindingAsync(entity);

        return ToBindingItem(entity);
    }

    public async Task<FanqieBookBindingItem?> GetBindingAsync(Guid userId, Guid novelId)
    {
        var binding = await _store.GetBindingByNovelIdAsync(userId, novelId);
        return binding is null ? null : ToBindingItem(binding);
    }

    public async Task<IReadOnlyList<FanqieChapterRemoteItem>> SyncRemoteChaptersAsync(Guid userId, Guid novelId, CancellationToken ct)
    {
        var binding = await RequireBindingAsync(userId, novelId);
        var auth = await RequireAuthAsync(userId);
        var volumeId = binding.DefaultVolumeId
            ?? (await _authorService.ListVolumesAsync(auth, binding.FanqieBookId, ct)).FirstOrDefault()?.VolumeId
            ?? throw new InvalidOperationException("无法获取番茄分卷信息。");

        var chapters = await _authorService.ListChaptersAsync(auth, binding.FanqieBookId, volumeId, ct);
        binding.LastSyncedAt = DateTime.UtcNow;
        binding.UpdatedAt = DateTime.UtcNow;
        await _store.UpsertBindingAsync(binding);

        return chapters.Select(ch => new FanqieChapterRemoteItem(ch.ItemId, ch.Title, ch.Status, ch.PublishTime)).ToList();
    }

    public async Task<FanqiePublishBatchResult> SubmitPublishAsync(
        Guid userId, Guid novelId, FanqiePublishChapterRequest request, CancellationToken ct)
    {
        var mode = NormalizeMode(request.Mode);
        var binding = await RequireBindingAsync(userId, novelId);
        var chapters = (await _novelStore.GetChaptersAsync(novelId))
            .Where(c => request.ChapterIds.Contains(c.Id))
            .OrderBy(c => c.ChapterNumber)
            .ToList();

        if (chapters.Count == 0)
            throw new InvalidOperationException("未选择有效章节。");

        if (chapters.Any(c => c.Status < 1))
            throw new InvalidOperationException("仅可上传已生成正文的章节。");

        var allowRepublish = request.AllowRepublish && mode == "draft";
        var totalWords = 0;
        foreach (var chapter in chapters)
        {
            if (!allowRepublish && await _store.HasSuccessfulTaskAsync(userId, novelId, chapter.Id))
                throw new InvalidOperationException($"第{chapter.ChapterNumber}章已成功上传过，请勿重复提交。如需更新内容，请使用「草稿上传」并勾选允许重新发布。");
            if (await _store.HasActiveTaskAsync(userId, novelId, chapter.Id))
                throw new InvalidOperationException($"第{chapter.ChapterNumber}章已有待执行发布任务。");

            var content = await _novelStore.GetContentAsync(novelId, chapter.Id);
            totalWords += FanqieContentFormatter.CountWords(content?.Content ?? string.Empty);
        }

        if (mode == "immediate" && totalWords > _options.DailyWordLimitHint)
        {
            throw new InvalidOperationException(
                $"本次选中章节合计约 {totalWords} 字，超过番茄单日建议上限 {_options.DailyWordLimitHint} 字。请减少选中章节、改用「草稿上传」或「定时发布」。");
        }

        var createdTasks = new List<FanqiePublishTaskEntity>();
        var baseTime = request.FirstPublishAt?.ToUniversalTime() ?? DateTime.UtcNow;
        var intervalHours = Math.Max(request.IntervalHours ?? 0, 0);

        for (var i = 0; i < chapters.Count; i++)
        {
            var chapter = chapters[i];

            var scheduledAt = mode == "scheduled"
                ? baseTime.AddHours(intervalHours * i)
                : DateTime.UtcNow;

            if (mode == "scheduled" && scheduledAt <= DateTime.UtcNow)
                throw new InvalidOperationException("定时发布时间必须是未来时间。");

            var task = new FanqiePublishTaskEntity
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                NovelId = novelId,
                ChapterId = chapter.Id,
                ChapterNumber = chapter.ChapterNumber,
                FanqieBookId = binding.FanqieBookId,
                Mode = mode,
                Status = scheduledAt <= DateTime.UtcNow.AddSeconds(5) ? 0 : 0,
                ScheduledUploadAt = scheduledAt,
                FanqiePublishAt = mode == "scheduled" ? scheduledAt : null,
                ChapterTitle = FanqieContentFormatter.BuildChapterTitle(chapter.ChapterNumber, chapter.Title),
                CreatedAt = DateTime.UtcNow
            };
            await _store.AddTaskAsync(task);
            createdTasks.Add(task);
        }

        foreach (var task in createdTasks.Where(t => t.ScheduledUploadAt <= DateTime.UtcNow.AddSeconds(5)))
        {
            await ExecuteTaskAsync(task, ct);
        }

        return new FanqiePublishBatchResult(
            createdTasks.Count,
            createdTasks.Select(ToTaskItem).ToList());
    }

    public async Task<IReadOnlyList<FanqieShortStorySummary>> ListRemoteShortStoriesAsync(Guid userId, CancellationToken ct)
    {
        var auth = await RequireAuthAsync(userId);
        try
        {
            var stories = await _authorService.ListShortStoriesAsync(auth, ct);
            return stories.Select(s => new FanqieShortStorySummary(s.StoryId, s.Title, s.WordCount)).ToList();
        }
        catch (FanqieApiException ex)
        {
            throw new InvalidOperationException(
                $"拉取番茄短故事列表失败（{ex.Path}）：{ex.Message}。请在 appsettings Fanqie:ShortStoryListPath 中更新抓包路径。", ex);
        }
    }

    public async Task<FanqieBookBindingItem> BindShortStoryAsync(
        Guid userId, Guid novelId, BindFanqieShortStoryRequest request, CancellationToken ct)
    {
        var novel = await _novelStore.FindByIdAsync(userId, novelId)
            ?? throw new InvalidOperationException("小说项目不存在。");
        if (novel.FictionFormat != 1)
            throw new InvalidOperationException("仅短篇小说可绑定番茄短故事。");

        var auth = await RequireAuthAsync(userId);
        string storyId;
        string? storyName;

        if (!string.IsNullOrWhiteSpace(request.FanqieStoryId))
        {
            storyId = ParseShortStoryIdFromInput(request.FanqieStoryId);
            storyName = request.FanqieStoryName ?? novel.Title;
        }
        else
        {
            var title = request.CreateTitle?.Trim() ?? novel.Title;
            var gender = request.Gender ?? novel.AudienceGender;
            try
            {
                storyId = await _authorService.CreateShortStoryAsync(
                    auth, title, novel.UserDescription, gender, request.CategoryId, ct);
            }
            catch (FanqieApiException ex)
            {
                throw new InvalidOperationException(
                    $"创建番茄短故事失败（{ex.Path}）：{ex.Message}。请在 appsettings Fanqie:ShortStoryCreatePath 中更新抓包路径。", ex);
            }
            storyName = title;
        }

        var existing = await _store.GetBindingByNovelIdAsync(userId, novelId);
        var entity = existing ?? new FanqieBookBindingEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            NovelId = novelId,
            CreatedAt = DateTime.UtcNow
        };

        entity.FanqieBookId = storyId;
        entity.FanqieBookName = storyName;
        entity.ContentKind = 1;
        entity.DefaultVolumeId = null;
        entity.DefaultVolumeName = null;
        entity.UpdatedAt = DateTime.UtcNow;
        await _store.UpsertBindingAsync(entity);
        return ToBindingItem(entity);
    }

    public async Task<FanqiePublishBatchResult> SubmitShortStoryPublishAsync(
        Guid userId, Guid novelId, FanqiePublishShortStoryRequest request, CancellationToken ct)
    {
        var mode = NormalizeMode(request.Mode);
        var binding = await RequireBindingAsync(userId, novelId);
        if (binding.ContentKind != 1)
            throw new InvalidOperationException("当前绑定不是番茄短故事，请重新绑定。");

        var chapters = await _novelStore.GetChaptersAsync(novelId);
        var chapter = chapters.OrderBy(c => c.ChapterNumber).FirstOrDefault()
            ?? throw new InvalidOperationException("短篇正文章节不存在。");
        if (chapter.Status < 1)
            throw new InvalidOperationException("请先生成短篇正文。");

        if (await _store.HasActiveTaskAsync(userId, novelId, chapter.Id))
            throw new InvalidOperationException("已有进行中的短故事发布任务。");

        var novel = await _novelStore.FindByIdAsync(userId, novelId);
        var task = new FanqiePublishTaskEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            NovelId = novelId,
            ChapterId = chapter.Id,
            ChapterNumber = chapter.ChapterNumber,
            FanqieBookId = binding.FanqieBookId,
            Mode = mode,
            Status = 0,
            ScheduledUploadAt = DateTime.UtcNow,
            ChapterTitle = novel?.Title ?? chapter.Title,
            CreatedAt = DateTime.UtcNow
        };
        await _store.AddTaskAsync(task);
        await ExecuteTaskAsync(task, ct);
        return new FanqiePublishBatchResult(1, [ToTaskItem(task)]);
    }

    public async Task<IReadOnlyList<FanqiePublishTaskItem>> ListTasksAsync(Guid userId, Guid novelId)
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
                _logger.LogWarning(ex, "Fanqie publish task failed taskId={TaskId}", task.Id);
            }
        }
    }

    public Task<FanqieShortStoryProbeResult> ProbeShortStoryPathsAsync(Guid userId, CancellationToken ct)
        => _shortStoryProbe.ProbeAsync(userId, ct);

    internal async Task ExecuteTaskAsync(FanqiePublishTaskEntity task, CancellationToken ct)
    {
        if (task.Status is 2 or 4) return;

        task.Status = 1;
        task.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateTaskAsync(task);

        try
        {
            var binding = await _store.GetBindingByNovelIdAsync(task.UserId, task.NovelId)
                ?? throw new InvalidOperationException("未绑定番茄作品。");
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
                if (task.Mode == "draft")
                {
                    var itemId = await _authorService.SaveShortStoryContentAsync(
                        auth, binding.FanqieBookId, title, html, ct);
                    task.FanqieItemId = itemId;
                }
                else
                {
                    var result = await _authorService.PublishShortStoryAsync(
                        auth, binding.FanqieBookId, task.FanqieItemId ?? string.Empty, title, html, ct);
                    task.FanqieItemId = result.ItemId;
                }
            }
            else
            {
            var draft = await _authorService.NewDraftAsync(auth, binding.FanqieBookId, ct);
            if (!string.IsNullOrWhiteSpace(binding.DefaultVolumeId))
            {
                draft = draft with { VolumeId = binding.DefaultVolumeId!, VolumeName = binding.DefaultVolumeName ?? draft.VolumeName };
            }

            await _authorService.SaveDraftContentAsync(auth, binding.FanqieBookId, draft, title, html, ct);

            if (task.Mode == "draft")
            {
                task.FanqieItemId = draft.ItemId;
            }
            else
            {
                long? timer = task.Mode == "scheduled" && task.FanqiePublishAt.HasValue
                    ? new DateTimeOffset(task.FanqiePublishAt.Value).ToUnixTimeSeconds()
                    : null;
                if (timer is > 0)
                {
                    timer = timer / 60 * 60;
                    if (timer * 1000 <= DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
                        throw new InvalidOperationException("定时发布时间必须是未来时间。");
                }

                var result = await _authorService.PublishExistingDraftAsync(
                    auth, binding.FanqieBookId, draft, title, html, timer, ct);
                task.FanqieItemId = result.ItemId;
            }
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

    private async Task<FanqieAuth> RequireAuthAsync(Guid userId)
    {
        var cred = await _store.GetCredentialAsync(userId)
            ?? throw new InvalidOperationException("尚未配置番茄凭证，请先在写作配置中绑定 Cookie。");
        if (cred.ExpiresAt.HasValue && cred.ExpiresAt.Value <= DateTime.UtcNow)
            throw new InvalidOperationException("番茄凭证已过期，请重新更新 Cookie。");
        return await LoadAuthAsync(cred);
    }

    private async Task<FanqieBookBindingEntity> RequireBindingAsync(Guid userId, Guid novelId)
        => await _store.GetBindingByNovelIdAsync(userId, novelId)
           ?? throw new InvalidOperationException("请先将本书绑定到番茄作品。");

    private Task<FanqieAuth> LoadAuthAsync(FanqieCredentialEntity cred)
        => Task.FromResult(new FanqieAuth(_protector.Decrypt(cred.EncryptedCookie), _protector.Decrypt(cred.EncryptedCsrfToken)));

    private static string NormalizeMode(string? mode) => mode?.Trim().ToLowerInvariant() switch
    {
        "immediate" or "publish" or "now" => "immediate",
        "scheduled" or "timer" or "schedule" => "scheduled",
        _ => "draft"
    };

    private static FanqieBookBindingItem ToBindingItem(FanqieBookBindingEntity entity) => new(
        entity.Id, entity.NovelId, entity.FanqieBookId, entity.FanqieBookName,
        entity.DefaultVolumeId, entity.DefaultVolumeName, entity.ContentKind, entity.CreatedAt, entity.LastSyncedAt);

    private static FanqiePublishTaskItem ToTaskItem(FanqiePublishTaskEntity entity) => new(
        entity.Id, entity.ChapterId, entity.ChapterNumber, entity.ChapterTitle, entity.Mode, entity.Status,
        entity.ScheduledUploadAt, entity.FanqiePublishAt, entity.FanqieItemId, entity.WordCount,
        entity.LastError, entity.RetryCount, entity.CreatedAt, entity.CompletedAt);

    /// <summary>从纯 ID 或 publish-short 编辑页 URL 中提取短故事 book_id。</summary>
    internal static string ParseShortStoryIdFromInput(string input)
    {
        var trimmed = input.Trim();
        var match = System.Text.RegularExpressions.Regex.Match(
            trimmed, @"publish-short/(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (match.Success) return match.Groups[1].Value;
        return trimmed;
    }
}
