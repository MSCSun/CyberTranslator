using CyberTranslator.Business.Knowledge.Abstractions;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;
using SqlSugar;

namespace CyberTranslator.Business.Knowledge.Services;

public sealed partial class KnowledgeService : IKnowledgeService
{
    private static readonly JsonSerializerOptions StreamJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly ISqlSugarClient _db;
    private readonly KnowledgeOptions _options;
    private readonly QdrantOptions _qdrant;
    private readonly DocumentParserRegistry _parsers;
    private readonly IKnowledgeExtractService _extract;
    private readonly IKnowledgeQueryRefineService _queryRefine;
    private readonly IKnowledgeGraphExtractService _graphExtract;
    private readonly IKnowledgeGraphStore _graphStore;
    private readonly IKnowledgeVectorStore _vectors;
    private readonly IEmbeddingClient _embedding;
    private readonly ILLMClient _llm;
    private readonly IModelRouter _modelRouter;
    private readonly IKnowledgeChatStore _chatStore;
    private readonly IKnowledgeUrlFetcher _urlFetcher;
    private readonly IKnowledgeProgressNotifier _notifier;
    private readonly IKnowledgeModalityRouter _modalityRouter;
    private readonly IMultimodalEmbedClient _mmEmbed;
    private readonly IKnowledgeImageCaptionService _imageCaption;
    private readonly ILogger<KnowledgeService> _logger;

    public KnowledgeService(
        ISqlSugarClient db,
        IOptions<KnowledgeOptions> options,
        IOptions<QdrantOptions> qdrant,
        DocumentParserRegistry parsers,
        IKnowledgeExtractService extract,
        IKnowledgeQueryRefineService queryRefine,
        IKnowledgeGraphExtractService graphExtract,
        IKnowledgeGraphStore graphStore,
        IKnowledgeVectorStore vectors,
        IEmbeddingClient embedding,
        ILLMClient llm,
        IModelRouter IModelRouter,
        IKnowledgeChatStore chatStore,
        IKnowledgeUrlFetcher urlFetcher,
        IKnowledgeProgressNotifier notifier,
        IKnowledgeModalityRouter modalityRouter,
        IMultimodalEmbedClient mmEmbed,
        IKnowledgeImageCaptionService imageCaption,
        ILogger<KnowledgeService> logger)
    {
        _db = db;
        _options = options.Value;
        _qdrant = qdrant.Value;
        _parsers = parsers;
        _extract = extract;
        _queryRefine = queryRefine;
        _graphExtract = graphExtract;
        _graphStore = graphStore;
        _vectors = vectors;
        _embedding = embedding;
        _llm = llm;
        _modelRouter = IModelRouter;
        _chatStore = chatStore;
        _urlFetcher = urlFetcher;
        _notifier = notifier;
        _modalityRouter = modalityRouter;
        _mmEmbed = mmEmbed;
        _imageCaption = imageCaption;
        _logger = logger;
    }

    public async Task<KnowledgeSpaceItem> CreateSpaceAsync(Guid userId, CreateKnowledgeSpaceRequest request, CancellationToken ct)
    {
        var name = (request.Name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("知识空间名称不能为空。");

        var ontologyCode = KnowledgeOntologyDefaults.Resolve(
            request.OntologyCode ?? _options.Graph.DefaultOntology).Code;

        var entity = new KnowledgeSpaceEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = name,
            Description = request.Description?.Trim(),
            OntologyCode = ontologyCode,
            CreatedAt = DateTime.UtcNow
        };
        await _db.Insertable(entity).ExecuteCommandAsync();
        await EnsureOntologyAsync(userId, entity, ct);
        await EnsureUncategorizedAsync(userId, entity.Id, ct);
        return await MapSpaceAsync(entity, ct);
    }

    public async Task<IReadOnlyList<KnowledgeSpaceItem>> ListSpacesAsync(Guid userId, CancellationToken ct)
    {
        var spaces = await _db.Queryable<KnowledgeSpaceEntity>()
            .Where(s => s.UserId == userId)
            .OrderBy(s => s.CreatedAt, OrderByType.Desc)
            .ToListAsync();
        var result = new List<KnowledgeSpaceItem>();
        foreach (var s in spaces)
            result.Add(await MapSpaceAsync(s, ct));
        return result;
    }

    public async Task<KnowledgeSpaceItem?> UpdateSpaceAsync(Guid userId, Guid spaceId, UpdateKnowledgeSpaceRequest request, CancellationToken ct)
    {
        var space = await RequireSpaceAsync(userId, spaceId, ct);
        if (request.Name is not null)
        {
            var name = request.Name.Trim();
            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidOperationException("知识空间名称不能为空。");
            space.Name = name;
        }

        if (request.Description is not null)
            space.Description = request.Description.Trim();
        if (request.OntologyCode is not null)
        {
            space.OntologyCode = KnowledgeOntologyDefaults.Resolve(request.OntologyCode).Code;
            await EnsureOntologyAsync(userId, space, ct);
            var onto = await _db.Queryable<KnowledgeOntologyEntity>()
                .Where(o => o.SpaceId == space.Id)
                .Take(1)
                .ToListAsync();
            if (onto.Count > 0)
            {
                var template = KnowledgeOntologyDefaults.Resolve(space.OntologyCode);
                onto[0].Code = template.Code;
                onto[0].Name = template.Name;
                onto[0].EntityTypesJson = KnowledgeOntologyDefaults.EntityTypesJson(template);
                onto[0].RelationTypesJson = KnowledgeOntologyDefaults.RelationTypesJson(template);
                onto[0].FieldHintsJson = KnowledgeOntologyDefaults.FieldHintsJson(template);
                onto[0].UpdatedAt = DateTime.UtcNow;
                await _db.Updateable(onto[0]).ExecuteCommandAsync();
            }
        }

        space.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(space).ExecuteCommandAsync();
        return await MapSpaceAsync(space, ct);
    }

    public async Task<bool> DeleteSpaceAsync(Guid userId, Guid spaceId, CancellationToken ct)
    {
        var space = await _db.Queryable<KnowledgeSpaceEntity>()
            .FirstAsync(s => s.Id == spaceId && s.UserId == userId);
        if (space is null) return false;

        var sources = await _db.Queryable<KnowledgeSourceEntity>()
            .Where(s => s.SpaceId == spaceId && s.UserId == userId)
            .ToListAsync();
        foreach (var source in sources)
            await DeleteSourceInternalAsync(source, ct);

        await _vectors.DeleteBySpaceAsync(userId, spaceId, ct);
        await _db.Deleteable<KnowledgeRelationEdge>().Where(r => r.SpaceId == spaceId).ExecuteCommandAsync();
        await _db.Deleteable<KnowledgeEntityNode>().Where(e => e.SpaceId == spaceId).ExecuteCommandAsync();
        await _db.Deleteable<KnowledgeExtractJobEntity>().Where(j => j.SpaceId == spaceId).ExecuteCommandAsync();
        await _db.Deleteable<KnowledgeOntologyEntity>().Where(o => o.SpaceId == spaceId).ExecuteCommandAsync();
        await _db.Deleteable<KnowledgeCrawlSiteEntity>().Where(c => c.SpaceId == spaceId).ExecuteCommandAsync();
        await _db.Deleteable<KnowledgeJobEntity>().Where(j => j.SpaceId == spaceId).ExecuteCommandAsync();
        await _db.Deleteable(space).ExecuteCommandAsync();

        var root = Path.Combine(_options.StorageRoot, userId.ToString("N"), spaceId.ToString("N"));
        if (Directory.Exists(root))
        {
            try { Directory.Delete(root, true); } catch { /* ignore */ }
        }

        return true;
    }

    public async Task<KnowledgeSourceItem> UploadAsync(Guid userId, Guid spaceId, IFormFile file, Guid categoryId, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        var category = await RequireCategoryAsync(userId, spaceId, categoryId, ct);
        if (file.Length <= 0)
            throw new InvalidOperationException("上传文件为空。");
        var maxBytes = _options.MaxUploadMb * 1024L * 1024L;
        if (file.Length > maxBytes)
            throw new InvalidOperationException($"文件超过上限 {_options.MaxUploadMb}MB。");

        var sourceId = Guid.NewGuid();
        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext)) ext = ".bin";
        var dir = Path.Combine(_options.StorageRoot, userId.ToString("N"), spaceId.ToString("N"), sourceId.ToString("N"));
        Directory.CreateDirectory(dir);
        var storagePath = Path.Combine(dir, "original" + ext.ToLowerInvariant());

        await using (var fs = File.Create(storagePath))
            await file.CopyToAsync(fs, ct);

        string hash;
        await using (var fs = File.OpenRead(storagePath))
            hash = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct)).ToLowerInvariant();

        var source = new KnowledgeSourceEntity
        {
            Id = sourceId,
            SpaceId = spaceId,
            UserId = userId,
            SourceType = "upload",
            Title = Path.GetFileNameWithoutExtension(file.FileName),
            OriginalFileName = file.FileName,
            StoragePath = storagePath,
            ContentHash = hash,
            MimeType = file.ContentType,
            Status = KnowledgeSourceStatus.Pending,
            CategoryId = category.Id,
            CreatedAt = DateTime.UtcNow
        };
        await _db.Insertable(source).ExecuteCommandAsync();
        await EnqueueIngestJobAsync(userId, spaceId, sourceId, ct);
        return await MapSourceAsync(source, ct);
    }

    public async Task<KnowledgeSourceItem> IngestUrlAsync(Guid userId, KnowledgeUrlIngestRequest request, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, request.SpaceId, ct);
        var category = await RequireCategoryAsync(userId, request.SpaceId, request.CategoryId, ct);
        var fetched = await _urlFetcher.FetchAsync(request.Url, ct);
        var sourceId = Guid.NewGuid();
        var dir = Path.Combine(_options.StorageRoot, userId.ToString("N"), request.SpaceId.ToString("N"), sourceId.ToString("N"));
        Directory.CreateDirectory(dir);
        var storagePath = Path.Combine(dir, "original.html");
        await File.WriteAllTextAsync(storagePath, fetched.Html, Encoding.UTF8, ct);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fetched.Html))).ToLowerInvariant();

        var source = new KnowledgeSourceEntity
        {
            Id = sourceId,
            SpaceId = request.SpaceId,
            UserId = userId,
            SourceType = "url",
            Title = string.IsNullOrWhiteSpace(request.Title) ? fetched.Title : request.Title!.Trim(),
            OriginalFileName = "page.html",
            SourceUrl = fetched.FinalUrl,
            StoragePath = storagePath,
            ContentHash = hash,
            MimeType = "text/html",
            Status = KnowledgeSourceStatus.Pending,
            CategoryId = category.Id,
            CreatedAt = DateTime.UtcNow
        };
        await _db.Insertable(source).ExecuteCommandAsync();
        await EnqueueIngestJobAsync(userId, request.SpaceId, sourceId, ct);
        return await MapSourceAsync(source, ct);
    }

    public async Task<IReadOnlyList<KnowledgeSourceItem>> ListSourcesAsync(
        Guid userId, Guid spaceId, string? category, string? tag, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        var sources = await _db.Queryable<KnowledgeSourceEntity>()
            .Where(s => s.UserId == userId && s.SpaceId == spaceId)
            .OrderBy(s => s.CreatedAt, OrderByType.Desc)
            .ToListAsync();

        var items = new List<KnowledgeSourceItem>();
        foreach (var s in sources)
        {
            var item = await MapSourceAsync(s, ct);
            if (!string.IsNullOrWhiteSpace(category) &&
                !string.Equals(item.Category, category, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!string.IsNullOrWhiteSpace(tag) &&
                !item.Tags.Any(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase)))
                continue;
            items.Add(item);
        }

        return items;
    }

    public async Task<KnowledgeSourceItem?> GetSourceAsync(Guid userId, Guid sourceId, CancellationToken ct)
    {
        var source = await _db.Queryable<KnowledgeSourceEntity>()
            .FirstAsync(s => s.Id == sourceId && s.UserId == userId);
        return source is null ? null : await MapSourceAsync(source, ct);
    }

    public async Task<IReadOnlyList<KnowledgeChunkItem>> ListChunksAsync(Guid userId, Guid sourceId, CancellationToken ct)
    {
        var source = await _db.Queryable<KnowledgeSourceEntity>()
            .FirstAsync(s => s.Id == sourceId && s.UserId == userId);
        if (source is null) return [];

        var chunks = await _db.Queryable<KnowledgeChunkEntity>()
            .Where(c => c.SourceId == sourceId && c.UserId == userId)
            .OrderBy(c => c.ChunkIndex)
            .ToListAsync();

        var parents = chunks
            .Where(c => c.ChunkRole == "parent")
            .ToDictionary(c => c.Id);

        return chunks.Select(c =>
        {
            string? parentContent = null;
            if (c.ParentChunkId is Guid pid && parents.TryGetValue(pid, out var parent))
                parentContent = parent.Content;
            return MapChunkItem(c, null, parentContent);
        }).ToList();
    }

    public async Task<(Stream Stream, string ContentType, string FileName)?> OpenChunkAssetAsync(
        Guid userId, Guid chunkId, CancellationToken ct)
    {
        var chunk = await _db.Queryable<KnowledgeChunkEntity>()
            .FirstAsync(c => c.Id == chunkId && c.UserId == userId);
        if (chunk is null || string.IsNullOrWhiteSpace(chunk.AssetPath))
            return null;

        var source = await _db.Queryable<KnowledgeSourceEntity>()
            .FirstAsync(s => s.Id == chunk.SourceId && s.UserId == userId);
        if (source is null || string.IsNullOrWhiteSpace(source.StoragePath))
            return null;

        var workDir = Path.GetDirectoryName(source.StoragePath)!;
        var abs = Path.IsPathRooted(chunk.AssetPath)
            ? chunk.AssetPath
            : Path.GetFullPath(Path.Combine(workDir, chunk.AssetPath));

        // 仅允许来源目录内文件
        var rootFull = Path.GetFullPath(workDir);
        if (!abs.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase) || !File.Exists(abs))
            return null;

        var ext = Path.GetExtension(abs).ToLowerInvariant();
        var contentType = ext switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            ".bmp" => "image/bmp",
            _ => "application/octet-stream"
        };
        Stream stream = File.OpenRead(abs);
        return (stream, contentType, Path.GetFileName(abs));
    }

    public async Task<bool> DeleteSourceAsync(Guid userId, Guid sourceId, CancellationToken ct)
    {
        var source = await _db.Queryable<KnowledgeSourceEntity>()
            .FirstAsync(s => s.Id == sourceId && s.UserId == userId);
        if (source is null) return false;
        await DeleteSourceInternalAsync(source, ct);
        return true;
    }

    public async Task<KnowledgeJobSummary> ReindexSourceAsync(Guid userId, Guid sourceId, CancellationToken ct)
    {
        var source = await _db.Queryable<KnowledgeSourceEntity>()
            .FirstAsync(s => s.Id == sourceId && s.UserId == userId)
            ?? throw new InvalidOperationException("来源不存在。");
        source.Status = KnowledgeSourceStatus.Pending;
        source.LastError = null;
        source.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(source).ExecuteCommandAsync();
        return await EnqueueIngestJobAsync(userId, source.SpaceId, sourceId, ct, KnowledgeJobType.Reindex);
    }

    public async Task<IReadOnlyList<KnowledgeJobSummary>> ListJobsAsync(Guid userId, Guid? spaceId, CancellationToken ct)
    {
        var q = _db.Queryable<KnowledgeJobEntity>().Where(j => j.UserId == userId);
        if (spaceId is Guid sid)
            q = q.Where(j => j.SpaceId == sid);
        var jobs = await q.OrderBy(j => j.CreatedAt, OrderByType.Desc).Take(50).ToListAsync();
        return jobs.Select(MapJob).ToList();
    }

    public async Task ProcessPendingJobsAsync(CancellationToken ct)
    {
        var jobs = await _db.Queryable<KnowledgeJobEntity>()
            .Where(j => j.Status == KnowledgeJobStatus.Pending)
            .OrderBy(j => j.CreatedAt)
            .Take(3)
            .ToListAsync();

        foreach (var job in jobs)
        {
            ct.ThrowIfCancellationRequested();
            job.Status = KnowledgeJobStatus.Running;
            job.Progress = 0.05;
            job.CurrentStep = "starting";
            job.UpdatedAt = DateTime.UtcNow;
            await _db.Updateable(job).ExecuteCommandAsync();
            await _notifier.NotifyJobProgressAsync(job.UserId, MapJob(job), ct);

            try
            {
                if (job.JobType is KnowledgeJobType.Ingest or KnowledgeJobType.Reindex)
                {
                    if (job.SourceId is null)
                        throw new InvalidOperationException("Ingest job missing SourceId.");
                    await RunIngestAsync(job, job.SourceId.Value, ct);
                }
                else if (job.JobType == KnowledgeJobType.Crawl)
                {
                    await RunCrawlJobAsync(job, ct);
                }
                else
                {
                    throw new InvalidOperationException($"Unsupported job type {job.JobType}");
                }

                job.Status = KnowledgeJobStatus.Completed;
                job.Progress = 1;
                job.CurrentStep = "done";
                job.CompletedAt = DateTime.UtcNow;
                job.UpdatedAt = DateTime.UtcNow;
                await _db.Updateable(job).ExecuteCommandAsync();
                await _notifier.NotifyJobCompletedAsync(job.UserId, MapJob(job), ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Knowledge job {JobId} failed", job.Id);
                job.Status = KnowledgeJobStatus.Failed;
                job.ErrorMessage = ex.Message;
                job.CurrentStep = "failed";
                job.CompletedAt = DateTime.UtcNow;
                job.UpdatedAt = DateTime.UtcNow;
                await _db.Updateable(job).ExecuteCommandAsync();
                if (job.SourceId is Guid sid)
                {
                    var source = await _db.Queryable<KnowledgeSourceEntity>().InSingleAsync(sid);
                    if (source is not null)
                    {
                        source.Status = KnowledgeSourceStatus.Failed;
                        source.LastError = ex.Message;
                        source.UpdatedAt = DateTime.UtcNow;
                        await _db.Updateable(source).ExecuteCommandAsync();
                    }
                }

                await _notifier.NotifyJobFailedAsync(job.UserId, job.Id, ex.Message, ct);
            }
        }
    }

    public async Task<KnowledgeAskResult> AskAsync(Guid userId, KnowledgeAskRequest request, CancellationToken ct)
    {
        var mode = (request.Mode ?? "answer").Trim().ToLowerInvariant();
        var steps = new List<KnowledgeAskStep>();

        var catalog = await LoadCategoryHintsAsync(userId, request.SpaceId, ct);
        var (chatSession, history) = await PrepareChatContextAsync(userId, request, ct);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var refined = await _queryRefine.RefineAsync(request.Question, ct, catalog, history);
        sw.Stop();
        steps.Add(new KnowledgeAskStep(
            "query_refine",
            "问句提炼",
            DescribeRefine(refined),
            sw.ElapsedMilliseconds));

        if (history.Count > 0)
        {
            steps.Add(new KnowledgeAskStep(
                "context",
                "会话上下文",
                $"带入近 {history.Count} 轮对话",
                0));
        }

        var (effectiveCategory, categorySource) = ResolveEffectiveCategory(request.Category, refined);

        // 检索用改写后的独立问句，便于追问命中
        var retrieveQuery = string.IsNullOrWhiteSpace(refined.Rewritten) ? request.Question : refined.Rewritten;
        sw.Restart();
        var (hits, appliedCategory, categoryNote) = await RetrieveWithAutoCategoryFallbackAsync(
            userId, request.SpaceId, retrieveQuery, effectiveCategory, categorySource,
            request.Tags, request.TopK, ct, refined);
        sw.Stop();
        steps.Add(new KnowledgeAskStep(
            "category",
            "类别归类",
            string.IsNullOrWhiteSpace(appliedCategory)
                ? categoryNote
                : $"{appliedCategory}（{categoryNote}）",
            0));
        steps.Add(new KnowledgeAskStep("retrieve", "向量检索", $"命中 {hits.Count} 条", sw.ElapsedMilliseconds));

        var useGraph = request.UseGraph != false && _options.Graph.Enabled;
        sw.Restart();
        var graphQuery = string.IsNullOrWhiteSpace(refined.Rewritten) ? request.Question : refined.Rewritten;
        IReadOnlyList<KnowledgeEntityItem> graphEntities = [];
        string graphContext = "";
        IReadOnlyList<Guid> graphEvidenceIds = [];
        if (useGraph)
        {
            (graphEntities, graphContext, graphEvidenceIds) =
                await BuildGraphContextAsync(userId, request.SpaceId, graphQuery, refined, ct);
            var fuse = await FuseGraphEvidenceChunksAsync(
                userId, request.SpaceId, hits, graphEvidenceIds, ct);
            hits = fuse.Hits;
            sw.Stop();
            steps.Add(new KnowledgeAskStep(
                "graph",
                "图谱上下文",
                string.IsNullOrWhiteSpace(graphContext)
                    ? "无匹配子图"
                    : $"实体 {graphEntities.Count} 个" + (fuse.Added > 0 ? $"，回灌证据块 {fuse.Added}" : ""),
                sw.ElapsedMilliseconds));
        }
        else
        {
            sw.Stop();
        }

        if (mode == "search")
        {
            var searchResult = new KnowledgeAskResult(
                "",
                "search",
                hits.Select((h, i) => ToCitation(i + 1, h)).ToList(),
                hits.Select(h => h.Chunk).ToList(),
                graphEntities,
                string.IsNullOrWhiteSpace(graphContext) ? null : graphContext,
                steps);
            if (chatSession is not null)
            {
                await PersistAskTurnAsync(
                    chatSession, request.Question, mode,
                    string.Join("\n\n", hits.Select((h, i) => $"[{i + 1}] {h.Chunk.Content}")),
                    searchResult.Citations, steps, null, null, graphEntities, ct);
            }

            return searchResult;
        }

        if (hits.Count == 0 && string.IsNullOrWhiteSpace(graphContext))
        {
            const string emptyAnswer = "知识库中未检索到相关片段，无法基于资料作答。请换个问法或先上传相关文档。";
            if (chatSession is not null)
            {
                await PersistAskTurnAsync(
                    chatSession, request.Question, mode, emptyAnswer, [], steps, null, null, graphEntities, ct);
            }

            return new KnowledgeAskResult(
                emptyAnswer,
                mode,
                [],
                null,
                graphEntities,
                null,
                steps);
        }

        var answerLlm = await ResolveAnswerLlmAsync(userId, mode, request.AnswerModel, ct);
        steps.Add(new KnowledgeAskStep("generate", "生成回答", $"模型 {answerLlm.DisplayLabel}", 0));

        sw.Restart();
        var raw = mode == "brief"
            ? await GenerateBriefAsync(request.Question, hits, graphContext, answerLlm, ct, history)
            : await GenerateAnswerAsync(request.Question, hits, graphContext, answerLlm, ct, history);
        sw.Stop();
        steps[^1] = steps[^1] with { Ms = sw.ElapsedMilliseconds };

        var (thinking, answer) = SplitThinking(raw);
        var evidenceTexts = hits
            .Select(h => h.ContextContent ?? h.Chunk.Content)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Cast<string>()
            .ToList();
        var fidelity = KnowledgeEvidenceFidelity.Enforce(answer, evidenceTexts);
        answer = fidelity.Answer;
        if (fidelity.Patched)
        {
            steps.Add(new KnowledgeAskStep(
                "evidence_fidelity",
                "证据保真",
                TruncateDetail(fidelity.Detail ?? "已用原文覆盖结构化内容", 80),
                0));
        }

        var citations = hits.Select((h, i) => ToCitation(i + 1, h)).ToList();
        if (chatSession is not null)
        {
            await PersistAskTurnAsync(
                chatSession, request.Question, mode, answer, citations, steps,
                thinking, answerLlm.DisplayLabel, graphEntities, ct);
        }

        return new KnowledgeAskResult(
            answer,
            mode,
            citations,
            null,
            graphEntities,
            string.IsNullOrWhiteSpace(graphContext) ? null : graphContext,
            steps,
            thinking,
            answerLlm.DisplayLabel);
    }

    public async IAsyncEnumerable<string> AskStreamAsync(
        Guid userId,
        KnowledgeAskRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var mode = (request.Mode ?? "answer").Trim().ToLowerInvariant();
        if (mode == "search")
        {
            var result = await AskAsync(userId, request with { Mode = "search" }, ct);
            foreach (var step in result.Steps ?? [])
                yield return JsonSerializer.Serialize(new { type = "step", phase = step.Phase, title = step.Title, detail = step.Detail, ms = step.Ms }, StreamJson);
            yield return JsonSerializer.Serialize(new
            {
                type = "citations",
                citations = result.Citations,
                hits = result.SearchHits,
                graphEntities = result.GraphEntities,
                steps = result.Steps
            }, StreamJson);
            yield break;
        }

        var catalog = await LoadCategoryHintsAsync(userId, request.SpaceId, ct);
        var (chatSession, history) = await PrepareChatContextAsync(userId, request, ct);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var refined = await _queryRefine.RefineAsync(request.Question, ct, catalog, history);
        sw.Stop();
        yield return JsonSerializer.Serialize(new
        {
            type = "step",
            phase = "query_refine",
            title = "问句提炼",
            detail = DescribeRefine(refined),
            ms = sw.ElapsedMilliseconds
        }, StreamJson);

        if (history.Count > 0)
        {
            yield return JsonSerializer.Serialize(new
            {
                type = "step",
                phase = "context",
                title = "会话上下文",
                detail = $"带入近 {history.Count} 轮对话",
                ms = 0
            }, StreamJson);
        }

        var (effectiveCategory, categorySource) = ResolveEffectiveCategory(request.Category, refined);
        var retrieveQuery = string.IsNullOrWhiteSpace(refined.Rewritten) ? request.Question : refined.Rewritten;
        sw.Restart();
        var (hits, appliedCategory, categoryNote) = await RetrieveWithAutoCategoryFallbackAsync(
            userId, request.SpaceId, retrieveQuery, effectiveCategory, categorySource,
            request.Tags, request.TopK, ct, refined);
        sw.Stop();
        yield return JsonSerializer.Serialize(new
        {
            type = "step",
            phase = "category",
            title = "类别归类",
            detail = string.IsNullOrWhiteSpace(appliedCategory)
                ? categoryNote
                : $"{appliedCategory}（{categoryNote}）",
            ms = 0
        }, StreamJson);
        yield return JsonSerializer.Serialize(new
        {
            type = "step",
            phase = "retrieve",
            title = "向量检索",
            detail = $"命中 {hits.Count} 条",
            ms = sw.ElapsedMilliseconds
        }, StreamJson);

        var useGraph = request.UseGraph != false && _options.Graph.Enabled;
        sw.Restart();
        var graphQuery = string.IsNullOrWhiteSpace(refined.Rewritten) ? request.Question : refined.Rewritten;
        IReadOnlyList<KnowledgeEntityItem> graphEntities = [];
        string graphContext = "";
        IReadOnlyList<Guid> graphEvidenceIds = [];
        if (useGraph)
        {
            (graphEntities, graphContext, graphEvidenceIds) =
                await BuildGraphContextAsync(userId, request.SpaceId, graphQuery, refined, ct);
            var fuse = await FuseGraphEvidenceChunksAsync(
                userId, request.SpaceId, hits, graphEvidenceIds, ct);
            hits = fuse.Hits;
            sw.Stop();
            yield return JsonSerializer.Serialize(new
            {
                type = "step",
                phase = "graph",
                title = "图谱上下文",
                detail = string.IsNullOrWhiteSpace(graphContext)
                    ? "无匹配子图"
                    : $"实体 {graphEntities.Count} 个" + (fuse.Added > 0 ? $"，回灌证据块 {fuse.Added}" : ""),
                ms = sw.ElapsedMilliseconds
            }, StreamJson);
        }
        else
        {
            sw.Stop();
        }

        var streamCitations = hits.Select((h, i) => ToCitation(i + 1, h)).ToList();
        yield return JsonSerializer.Serialize(new
        {
            type = "citations",
            citations = streamCitations,
            graphEntities,
            graphContext = string.IsNullOrWhiteSpace(graphContext) ? null : graphContext
        }, StreamJson);

        if (hits.Count == 0 && string.IsNullOrWhiteSpace(graphContext))
        {
            const string emptyText = "知识库中未检索到相关片段，无法基于资料作答。";
            yield return JsonSerializer.Serialize(new
            {
                type = "token",
                text = emptyText
            }, StreamJson);
            if (chatSession is not null)
            {
                await PersistAskTurnAsync(
                    chatSession, request.Question, mode, emptyText, [], null, null, null, graphEntities, ct);
            }

            yield return JsonSerializer.Serialize(new { type = "done" }, StreamJson);
            yield break;
        }

        var answerLlm = await ResolveAnswerLlmAsync(userId, mode, request.AnswerModel, ct);
        yield return JsonSerializer.Serialize(new
        {
            type = "step",
            phase = "generate",
            title = "生成回答",
            detail = $"模型 {answerLlm.DisplayLabel}",
            ms = 0
        }, StreamJson);

        var prompt = mode == "brief"
            ? BuildBriefPrompt(request.Question, hits, graphContext, history)
            : BuildAnswerPrompt(request.Question, hits, graphContext, history);

        var hasStructured = KnowledgeEvidenceFidelity.EvidenceHasStructuredFacts(
            hits.Select(h => h.ContextContent ?? h.Chunk.Content ?? ""));
        var temperature = hasStructured ? 0.1 : 0.3;
        var modelArg = answerLlm.IsRemote ? null : answerLlm.LocalModel;

        var raw = new StringBuilder();
        var answerSb = new StringBuilder();
        var thinkingSb = new StringBuilder();
        var parser = new ThinkTagStreamParser();

        await foreach (var token in answerLlm.Client.StreamAsync(
                           prompt, ct, model: modelArg, temperature: temperature, maxTokens: 3200))
        {
            if (string.IsNullOrEmpty(token)) continue;
            raw.Append(token);
            foreach (var (type, text) in parser.Feed(token))
            {
                if (type == "thinking")
                {
                    thinkingSb.Append(text);
                    yield return JsonSerializer.Serialize(new { type = "thinking", text }, StreamJson);
                }
                else
                {
                    answerSb.Append(text);
                    yield return JsonSerializer.Serialize(new { type = "token", text }, StreamJson);
                }
            }
        }

        foreach (var (type, text) in parser.Flush())
        {
            if (type == "thinking")
            {
                thinkingSb.Append(text);
                yield return JsonSerializer.Serialize(new { type = "thinking", text }, StreamJson);
            }
            else
            {
                answerSb.Append(text);
                yield return JsonSerializer.Serialize(new { type = "token", text }, StreamJson);
            }
        }

        // Fallback when tags only become valid after the full buffer is available.
        var (thinking, answer) = SplitThinking(raw.ToString());
        if (!string.IsNullOrWhiteSpace(thinking) && thinkingSb.Length == 0)
        {
            yield return JsonSerializer.Serialize(new { type = "thinking", text = thinking }, StreamJson);
            answer = string.IsNullOrWhiteSpace(answer) ? answerSb.ToString() : answer;
        }
        else if (string.IsNullOrWhiteSpace(answer))
        {
            answer = answerSb.ToString();
        }

        var evidenceTexts = hits
            .Select(h => h.ContextContent ?? h.Chunk.Content)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Cast<string>()
            .ToList();
        var fidelity = KnowledgeEvidenceFidelity.Enforce(answer, evidenceTexts);
        answer = fidelity.Answer;
        if (fidelity.Patched)
        {
            yield return JsonSerializer.Serialize(new
            {
                type = "step",
                phase = "evidence_fidelity",
                title = "证据保真",
                detail = TruncateDetail(fidelity.Detail ?? "已用原文覆盖结构化内容", 80),
                ms = 0
            }, StreamJson);
            yield return JsonSerializer.Serialize(new { type = "replace", text = fidelity.Answer }, StreamJson);
        }
        else if (!string.IsNullOrWhiteSpace(thinking) &&
                 !string.Equals(answerSb.ToString().Trim(), answer, StringComparison.Ordinal))
        {
            yield return JsonSerializer.Serialize(new { type = "replace", text = answer }, StreamJson);
        }

        if (chatSession is not null)
        {
            var finalThinking = !string.IsNullOrWhiteSpace(thinking) ? thinking : thinkingSb.ToString();
            if (string.IsNullOrWhiteSpace(finalThinking)) finalThinking = null;
            await PersistAskTurnAsync(
                chatSession,
                request.Question,
                mode,
                answer,
                streamCitations,
                null,
                finalThinking,
                answerLlm.DisplayLabel,
                graphEntities,
                ct);
        }

        yield return JsonSerializer.Serialize(new { type = "done", answerModel = answerLlm.DisplayLabel }, StreamJson);
    }

    public Task<KnowledgeAskResult> SearchAsync(Guid userId, KnowledgeSearchRequest request, CancellationToken ct) =>
        AskAsync(userId, new KnowledgeAskRequest(request.SpaceId, request.Query, "search", request.Category, request.Tags, request.TopK), ct);

    public async Task<(byte[] ZipBytes, string FileName)> ExportBriefAsync(
        Guid userId, KnowledgeExportBriefRequest request, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, request.SpaceId, ct);
        var chunks = new List<KnowledgeChunkEntity>();
        if (request.ChunkIds is { Count: > 0 })
        {
            chunks = await _db.Queryable<KnowledgeChunkEntity>()
                .Where(c => c.UserId == userId && c.SpaceId == request.SpaceId && request.ChunkIds.Contains(c.Id))
                .ToListAsync();
        }
        else if (!string.IsNullOrWhiteSpace(request.Question))
        {
            var catalog = await LoadCategoryHintsAsync(userId, request.SpaceId, ct);
            var refined = await _queryRefine.RefineAsync(request.Question!, ct, catalog);
            var (effectiveCategory, categorySource) = ResolveEffectiveCategory(null, refined);
            var (hits, _, _) = await RetrieveWithAutoCategoryFallbackAsync(
                userId, request.SpaceId, request.Question!, effectiveCategory, categorySource,
                null, _options.SearchTopK, ct, refined);
            var ids = hits.Select(h => h.Chunk.Id).ToList();
            chunks = await _db.Queryable<KnowledgeChunkEntity>()
                .Where(c => ids.Contains(c.Id))
                .ToListAsync();
        }

        if (chunks.Count == 0)
            throw new InvalidOperationException("没有可导出的引用片段。");

        var brief = request.BriefMarkdown;
        if (string.IsNullOrWhiteSpace(brief))
        {
            if (!string.IsNullOrWhiteSpace(request.Question))
            {
                var ask = await AskAsync(userId, new KnowledgeAskRequest(request.SpaceId, request.Question!, "brief"), ct);
                brief = ask.Answer;
            }
            else
            {
                brief = "# 资料梳理\n\n（未提供问题，仅导出选中引用片段）\n";
            }
        }

        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            var briefEntry = zip.CreateEntry("brief.md");
            await using (var w = new StreamWriter(briefEntry.Open(), Encoding.UTF8))
            {
                await w.WriteAsync(brief);
                await w.WriteLineAsync();
                await w.WriteLineAsync();
                await w.WriteLineAsync("## 引用列表");
                for (var i = 0; i < chunks.Count; i++)
                {
                    var doc = await _db.Queryable<KnowledgeDocumentEntity>().InSingleAsync(chunks[i].DocumentId);
                    await w.WriteLineAsync($"- [{i + 1}] {doc?.Title ?? "文档"} / chunk#{chunks[i].ChunkIndex}");
                }
            }

            for (var i = 0; i < chunks.Count; i++)
            {
                var entry = zip.CreateEntry($"citations/{i + 1:00}.txt");
                await using var w = new StreamWriter(entry.Open(), Encoding.UTF8);
                var doc = await _db.Queryable<KnowledgeDocumentEntity>().InSingleAsync(chunks[i].DocumentId);
                await w.WriteLineAsync($"Title: {doc?.Title}");
                await w.WriteLineAsync($"Chunk: {chunks[i].ChunkIndex}");
                await w.WriteLineAsync($"Anchor: {chunks[i].Anchor}");
                await w.WriteLineAsync("---");
                await w.WriteAsync(chunks[i].Content);
            }
        }

        return (ms.ToArray(), $"knowledge-brief-{DateTime.UtcNow:yyyyMMddHHmmss}.zip");
    }

    public async Task<KnowledgeCrawlSiteItem> CreateCrawlSiteAsync(Guid userId, CreateKnowledgeCrawlSiteRequest request, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, request.SpaceId, ct);
        var category = await RequireCategoryAsync(userId, request.SpaceId, request.CategoryId, ct);
        if (!Uri.TryCreate(request.SeedUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException("SeedUrl 必须是 http/https 绝对地址。");

        EnsureHostAllowed(uri.Host);

        var entity = new KnowledgeCrawlSiteEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SpaceId = request.SpaceId,
            SeedUrl = uri.AbsoluteUri,
            AllowedHost = uri.Host.ToLowerInvariant(),
            MaxDepth = Math.Clamp(request.MaxDepth ?? _options.CrawlDefaultMaxDepth, 0, 3),
            MaxPages = Math.Clamp(request.MaxPages ?? _options.CrawlDefaultMaxPages, 1, 100),
            IsEnabled = true,
            CategoryId = category.Id,
            CreatedAt = DateTime.UtcNow
        };
        await _db.Insertable(entity).ExecuteCommandAsync();
        return MapCrawl(entity, category.Name);
    }

    public async Task<IReadOnlyList<KnowledgeCrawlSiteItem>> ListCrawlSitesAsync(Guid userId, Guid spaceId, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        var list = await _db.Queryable<KnowledgeCrawlSiteEntity>()
            .Where(c => c.UserId == userId && c.SpaceId == spaceId)
            .OrderBy(c => c.CreatedAt, OrderByType.Desc)
            .ToListAsync();
        var catIds = list.Where(c => c.CategoryId is Guid).Select(c => c.CategoryId!.Value).Distinct().ToList();
        var cats = catIds.Count == 0
            ? new Dictionary<Guid, string>()
            : (await _db.Queryable<KnowledgeCategoryEntity>()
                .Where(c => catIds.Contains(c.Id))
                .ToListAsync())
            .ToDictionary(c => c.Id, c => c.Name);
        return list.Select(e => MapCrawl(e, e.CategoryId is Guid id && cats.TryGetValue(id, out var n) ? n : null)).ToList();
    }

    public async Task<KnowledgeJobSummary> RunCrawlAsync(Guid userId, RunKnowledgeCrawlRequest request, CancellationToken ct)
    {
        var site = await _db.Queryable<KnowledgeCrawlSiteEntity>()
            .FirstAsync(c => c.Id == request.CrawlSiteId && c.UserId == userId)
            ?? throw new InvalidOperationException("爬虫站点不存在。");

        var job = new KnowledgeJobEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SpaceId = site.SpaceId,
            JobType = KnowledgeJobType.Crawl,
            Status = KnowledgeJobStatus.Pending,
            Progress = 0,
            CurrentStep = "queued",
            PayloadJson = JsonSerializer.Serialize(new { crawlSiteId = site.Id }),
            CreatedAt = DateTime.UtcNow
        };
        await _db.Insertable(job).ExecuteCommandAsync();
        return MapJob(job);
    }

    public async Task ProcessDueCrawlSitesAsync(CancellationToken ct)
    {
        // 定时同步：对超过 24h 未爬取且启用的站点自动入队（避免重复 pending）
        var due = await _db.Queryable<KnowledgeCrawlSiteEntity>()
            .Where(c => c.IsEnabled)
            .Where(c => c.LastCrawledAt == null || c.LastCrawledAt < DateTime.UtcNow.AddHours(-24))
            .Take(5)
            .ToListAsync();

        foreach (var site in due)
        {
            var pending = await _db.Queryable<KnowledgeJobEntity>()
                .AnyAsync(j => j.UserId == site.UserId
                               && j.SpaceId == site.SpaceId
                               && j.JobType == KnowledgeJobType.Crawl
                               && (j.Status == KnowledgeJobStatus.Pending || j.Status == KnowledgeJobStatus.Running)
                               && j.PayloadJson!.Contains(site.Id.ToString()));
            if (pending) continue;
            await RunCrawlAsync(site.UserId, new RunKnowledgeCrawlRequest(site.Id), ct);
        }
    }

    private async Task RunIngestAsync(KnowledgeJobEntity job, Guid sourceId, CancellationToken ct)
    {
        var source = await _db.Queryable<KnowledgeSourceEntity>().InSingleAsync(sourceId)
                     ?? throw new InvalidOperationException("Source not found.");

        async Task Progress(double p, string step)
        {
            job.Progress = p;
            job.CurrentStep = step;
            job.UpdatedAt = DateTime.UtcNow;
            await _db.Updateable(job).ExecuteCommandAsync();
            await _notifier.NotifyJobProgressAsync(job.UserId, MapJob(job), ct);
        }

        source.Status = KnowledgeSourceStatus.Parsing;
        source.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(source).ExecuteCommandAsync();
        await Progress(0.08, "classify");

        if (string.IsNullOrWhiteSpace(source.StoragePath) || !File.Exists(source.StoragePath))
            throw new InvalidOperationException("原文件不存在。");

        var workDir = Path.GetDirectoryName(source.StoragePath)!;
        await Progress(0.15, "ocr|asr|extract_images");
        var tree = await _modalityRouter.BuildTreeAsync(
            source.StoragePath,
            source.OriginalFileName ?? source.StoragePath,
            source.MimeType,
            workDir,
            ct);

        await Progress(0.28, "caption_images");
        var captionWarnings = new List<string>();
        var captioned = await _imageCaption.CaptionImagesAsync(
            source.UserId,
            tree,
            workDir,
            ct,
            w => captionWarnings.Add(w));
        if (captionWarnings.Count > 0)
        {
            _logger.LogInformation(
                "Source {SourceId} image caption warnings: {Warnings}",
                source.Id,
                string.Join(" | ", captionWarnings.Take(5)));
        }

        var textPath = Path.Combine(workDir, "fulltext.txt");
        await File.WriteAllTextAsync(textPath, tree.FullText, Encoding.UTF8, ct);
        var treePath = Path.Combine(workDir, "asset_tree.json");
        await File.WriteAllTextAsync(treePath, JsonSerializer.Serialize(tree, KnowledgeJson.Camel), Encoding.UTF8, ct);

        source.WordCount = tree.FullText.Length;
        source.Title = string.IsNullOrWhiteSpace(source.Title) ? tree.Title : source.Title;
        source.ParseEngine = tree.ParseEngine;
        source.PrimaryModality = tree.PrimaryModality;
        await _db.Updateable(source).ExecuteCommandAsync();

        await Progress(0.35, $"structure|images_captioned:{captioned}");
        var pieces = ParentChildChunkBuilder.Build(
            tree,
            _options.ChunkSizeChars,
            _options.ChunkOverlapChars,
            _options.MediaParentWindowMs);
        if (pieces.Count == 0)
            throw new InvalidOperationException("分块结果为空。");

        // 仅对 child（及无 child 时的 parent）做向量检索嵌入
        var embedTargets = pieces.Where(p => p.ChunkRole == "child").ToList();
        if (embedTargets.Count == 0)
            embedTargets = pieces.ToList();

        source.Status = KnowledgeSourceStatus.Extracting;
        await _db.Updateable(source).ExecuteCommandAsync();
        await Progress(0.45, "extracting");

        var extract = await _extract.ExtractDocumentAsync(source.Title, tree.FullText, ct);

        await _vectors.DeleteBySourceAsync(source.UserId, source.Id, ct);
        var oldDocs = await _db.Queryable<KnowledgeDocumentEntity>().Where(d => d.SourceId == source.Id).ToListAsync();
        var preservedCategoryId = source.CategoryId ?? oldDocs.FirstOrDefault()?.CategoryId;
        foreach (var od in oldDocs)
            await _db.Deleteable<KnowledgeChunkEntity>().Where(c => c.DocumentId == od.Id).ExecuteCommandAsync();
        await _db.Deleteable<KnowledgeDocumentEntity>().Where(d => d.SourceId == source.Id).ExecuteCommandAsync();

        KnowledgeCategoryEntity? categoryEntity = null;
        if (preservedCategoryId is Guid cid)
        {
            categoryEntity = await _db.Queryable<KnowledgeCategoryEntity>()
                .FirstAsync(c => c.Id == cid && c.SpaceId == source.SpaceId);
        }

        if (categoryEntity is null)
        {
            categoryEntity = await EnsureUncategorizedEntityAsync(source.UserId, source.SpaceId, ct);
            source.CategoryId = categoryEntity.Id;
            await _db.Updateable(source).ExecuteCommandAsync();
        }

        var userCategoryName = categoryEntity.Name;
        var tags = extract.Tags.ToList();
        // 原自动内容形态分类写入 Tags，不覆盖行业 Category
        if (!string.IsNullOrWhiteSpace(extract.Category)
            && !string.Equals(extract.Category, userCategoryName, StringComparison.OrdinalIgnoreCase)
            && tags.All(t => !t.StartsWith("形态:", StringComparison.Ordinal)))
        {
            tags.Insert(0, $"形态:{extract.Category}");
        }

        var document = new KnowledgeDocumentEntity
        {
            Id = Guid.NewGuid(),
            SourceId = source.Id,
            SpaceId = source.SpaceId,
            UserId = source.UserId,
            Title = string.IsNullOrWhiteSpace(extract.Title) ? source.Title : extract.Title,
            Language = extract.Language,
            Category = userCategoryName,
            CategoryId = categoryEntity.Id,
            TagsJson = JsonSerializer.Serialize(tags),
            Summary = extract.Summary,
            EntitiesJson = JsonSerializer.Serialize(extract.Entities),
            FullTextPath = textPath,
            ChunkCount = pieces.Count,
            CreatedAt = DateTime.UtcNow
        };
        await _db.Insertable(document).ExecuteCommandAsync();

        source.Status = KnowledgeSourceStatus.Indexing;
        source.Title = document.Title;
        await _db.Updateable(source).ExecuteCommandAsync();
        await Progress(0.55, "embed_text");

        if (_qdrant.Enabled)
            await _vectors.EnsureCollectionAsync(ct);
        if (_mmEmbed.IsEnabled && _qdrant.Enabled)
            await _vectors.EnsureMultimodalCollectionAsync(_mmEmbed.VectorSize, ct);

        var chunkEntities = new List<KnowledgeChunkEntity>();
        var vectorOk = 0;
        var vectorFail = 0;
        var mmOk = 0;
        var embedSet = embedTargets.Select(e => e.Id).ToHashSet();

        for (var i = 0; i < pieces.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var piece = pieces[i];
            string? vectorId = null;
            string? mmVectorId = null;

            var payload = new KnowledgeVectorPayload(
                piece.ParentChunkId,
                piece.Modality,
                piece.Lane,
                piece.HeadingPath,
                piece.Page,
                piece.StartMs,
                piece.EndMs,
                piece.ProvenanceLabel,
                piece.ChunkRole);

            if (embedSet.Contains(piece.Id))
            {
                // 与检索侧对称：只嵌正文，避免 [category]/tags 前缀造成查询/入库不对称
                float[]? vector = null;
                try
                {
                    vector = await _embedding.EmbedAsync(piece.Content, ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Embed failed for chunk {ChunkIndex} of source {SourceId}", piece.ChunkIndex, source.Id);
                }

                if (vector is { Length: > 0 } && _qdrant.Enabled)
                {
                    var ok = await _vectors.TryUpsertChunkAsync(
                        source.UserId, source.SpaceId, source.Id, document.Id, piece.Id,
                        document.Title, document.Category, tags, vector, ct, payload);
                    if (ok)
                    {
                        vectorId = piece.Id.ToString();
                        vectorOk++;
                    }
                    else
                    {
                        vectorFail++;
                    }
                }

                if (_mmEmbed.IsEnabled && (piece.Lane is "both" or "multimodal" || piece.Modality is "image" or "ocr" or "transcript"))
                {
                    await Progress(0.55 + 0.35 * (i + 1) / pieces.Count, "embed_mm");
                    float[]? mmVec = null;
                    if (!string.IsNullOrWhiteSpace(piece.AssetPath))
                    {
                        var abs = Path.IsPathRooted(piece.AssetPath)
                            ? piece.AssetPath
                            : Path.Combine(workDir, piece.AssetPath);
                        mmVec = await _mmEmbed.EmbedImageAsync(abs, ct);
                    }

                    mmVec ??= await _mmEmbed.EmbedTextAsync(piece.Content, ct);
                    if (mmVec is { Length: > 0 } && _qdrant.Enabled)
                    {
                        var okMm = await _vectors.TryUpsertMultimodalChunkAsync(
                            source.UserId, source.SpaceId, source.Id, document.Id, piece.Id,
                            document.Title, document.Category, tags, mmVec, _mmEmbed.VectorSize, ct, payload);
                        if (okMm)
                        {
                            mmVectorId = piece.Id.ToString();
                            mmOk++;
                        }
                    }
                }
            }

            chunkEntities.Add(new KnowledgeChunkEntity
            {
                Id = piece.Id,
                DocumentId = document.Id,
                SourceId = source.Id,
                SpaceId = source.SpaceId,
                UserId = source.UserId,
                ChunkIndex = piece.ChunkIndex,
                Content = piece.Content,
                Summary = piece.Summary,
                Anchor = piece.Anchor,
                VectorId = vectorId,
                ParentChunkId = piece.ParentChunkId,
                ChunkRole = piece.ChunkRole,
                Modality = piece.Modality,
                Lane = piece.Lane,
                HeadingPath = piece.HeadingPath,
                Page = piece.Page,
                Slide = piece.Slide,
                StartMs = piece.StartMs,
                EndMs = piece.EndMs,
                AssetPath = piece.AssetPath,
                BBoxJson = piece.BBoxJson,
                ProvenanceLabel = piece.ProvenanceLabel,
                MmVectorId = mmVectorId,
                TokenEstimate = Math.Max(1, piece.Content.Length / 2),
                CreatedAt = DateTime.UtcNow
            });

            if (i % 5 == 0 || i == pieces.Count - 1)
                await Progress(0.55 + 0.4 * (i + 1) / pieces.Count, $"indexing {i + 1}/{pieces.Count}");
        }

        await _db.Insertable(chunkEntities).ExecuteCommandAsync();

        source.Status = KnowledgeSourceStatus.Ready;
        var notes = new List<string>();
        if (vectorFail > 0 && vectorOk == 0)
            notes.Add("文档已解析入库（仅关键词检索）。Qdrant 未连接，请启动后点「重索引」。");
        else if (vectorFail > 0)
            notes.Add($"部分文本向量写入失败（成功 {vectorOk}/{vectorOk + vectorFail}）。");
        if (_mmEmbed.IsEnabled && mmOk == 0 && embedTargets.Any(e => e.Lane is "both" or "multimodal"))
            notes.Add("多模态嵌入未写入（检查 MultimodalEmbed 配置）。");
        source.LastError = notes.Count > 0 ? string.Join(" ", notes) : null;
        source.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(source).ExecuteCommandAsync();
        await Progress(0.98, "ready");

        if (_options.Graph.Enabled && _options.Graph.AutoExtractOnReady)
        {
            try
            {
                await EnqueueGraphExtractAsync(source.UserId, source.Id, ct);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Auto graph extract skipped for {SourceId}", source.Id);
            }
        }
    }

    private async Task RunCrawlJobAsync(KnowledgeJobEntity job, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(job.PayloadJson))
            throw new InvalidOperationException("Crawl payload missing.");
        using var doc = JsonDocument.Parse(job.PayloadJson);
        if (!doc.RootElement.TryGetProperty("crawlSiteId", out var idEl) ||
            !Guid.TryParse(idEl.GetString(), out var crawlSiteId))
            throw new InvalidOperationException("Invalid crawlSiteId.");

        var site = await _db.Queryable<KnowledgeCrawlSiteEntity>().InSingleAsync(crawlSiteId)
                   ?? throw new InvalidOperationException("Crawl site not found.");

        EnsureHostAllowed(site.AllowedHost);
        var urls = await _urlFetcher.CrawlAsync(site.SeedUrl, site.AllowedHost, site.MaxDepth, site.MaxPages, ct);
        var i = 0;
        foreach (var page in urls)
        {
            ct.ThrowIfCancellationRequested();
            i++;
            job.Progress = (double)i / Math.Max(1, urls.Count);
            job.CurrentStep = $"crawl {i}/{urls.Count}";
            job.UpdatedAt = DateTime.UtcNow;
            await _db.Updateable(job).ExecuteCommandAsync();
            await _notifier.NotifyJobProgressAsync(job.UserId, MapJob(job), ct);

            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(page.Html))).ToLowerInvariant();
            var exists = await _db.Queryable<KnowledgeSourceEntity>()
                .AnyAsync(s => s.UserId == job.UserId && s.SpaceId == job.SpaceId && s.ContentHash == hash);
            if (exists) continue;

            try
            {
                await IngestFetchedPageAsync(job.UserId, job.SpaceId, page, "crawl", site.CategoryId, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Skip crawl page {Url}", page.FinalUrl);
            }
        }

        site.LastCrawledAt = DateTime.UtcNow;
        await _db.Updateable(site).ExecuteCommandAsync();
    }

    private async Task IngestFetchedPageAsync(
        Guid userId, Guid spaceId, FetchedPage page, string sourceType, Guid? categoryId, CancellationToken ct)
    {
        var sourceId = Guid.NewGuid();
        var dir = Path.Combine(_options.StorageRoot, userId.ToString("N"), spaceId.ToString("N"), sourceId.ToString("N"));
        Directory.CreateDirectory(dir);
        var storagePath = Path.Combine(dir, "original.html");
        await File.WriteAllTextAsync(storagePath, page.Html, Encoding.UTF8, ct);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(page.Html))).ToLowerInvariant();

        Guid? resolvedCategoryId = categoryId;
        if (resolvedCategoryId is null)
        {
            var unc = await EnsureUncategorizedEntityAsync(userId, spaceId, ct);
            resolvedCategoryId = unc.Id;
        }

        var source = new KnowledgeSourceEntity
        {
            Id = sourceId,
            SpaceId = spaceId,
            UserId = userId,
            SourceType = sourceType,
            Title = page.Title,
            OriginalFileName = "page.html",
            SourceUrl = page.FinalUrl,
            StoragePath = storagePath,
            ContentHash = hash,
            MimeType = "text/html",
            Status = KnowledgeSourceStatus.Pending,
            CategoryId = resolvedCategoryId,
            CreatedAt = DateTime.UtcNow
        };
        await _db.Insertable(source).ExecuteCommandAsync();
        await EnqueueIngestJobAsync(userId, spaceId, sourceId, ct);
    }

    private async Task<List<RetrievedHit>> RetrieveAsync(
        Guid userId,
        Guid spaceId,
        string query,
        string? category,
        IReadOnlyList<string>? tags,
        int? topK,
        CancellationToken ct,
        KnowledgeRefinedQuery? refined = null)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        var k = Math.Clamp(topK ?? _options.SearchTopK, 1, 30);
        refined ??= await _queryRefine.RefineAsync(query, ct);
        var analysis = KnowledgeQueryAnalyzer.FromRefined(refined);
        var vectorHits = new List<KnowledgeVectorHit>();

        if (_qdrant.Enabled)
        {
            try
            {
                var vector = await _embedding.EmbedAsync(analysis.EmbedQuery, ct);
                var candidateK = Math.Clamp(k * 4, 16, 48);
                var candidateThreshold = Math.Max(0.25, _options.ScoreThreshold - 0.12);
                vectorHits = (await _vectors.SearchAsync(
                    userId, spaceId, vector, candidateK, candidateThreshold, category, tags, ct)).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Vector search failed; falling back to keyword search.");
            }

            if (_mmEmbed.IsEnabled)
            {
                try
                {
                    var mmVec = await _mmEmbed.EmbedTextAsync(analysis.EmbedQuery, ct);
                    if (mmVec is { Length: > 0 })
                    {
                        var mmHits = await _vectors.SearchMultimodalAsync(
                            userId, spaceId, mmVec, _mmEmbed.VectorSize, k * 2, _options.ScoreThreshold, ct,
                            category, tags);
                        foreach (var h in mmHits)
                        {
                            var existing = vectorHits.FirstOrDefault(v => v.ChunkId == h.ChunkId);
                            if (existing is null)
                                vectorHits.Add(h);
                            else if (h.Score > existing.Score)
                            {
                                vectorHits.Remove(existing);
                                vectorHits.Add(h with { Score = Math.Max(existing.Score, h.Score) + 0.05 });
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Multimodal search failed; continuing with text lane.");
                }
            }
        }

        var chunkQuery = _db.Queryable<KnowledgeChunkEntity>()
            .Where(c => c.UserId == userId && c.SpaceId == spaceId)
            .Where(c => c.ChunkRole == null || c.ChunkRole == "child");

        List<KnowledgeChunkEntity> pool;
        var spaceChunkCount = await chunkQuery.CountAsync();
        if (spaceChunkCount <= _options.InMemoryScoreMaxChunks)
        {
            pool = await chunkQuery.ToListAsync();
        }
        else
        {
            var ids = vectorHits.Select(h => h.ChunkId).ToHashSet();
            foreach (var term in analysis.ExpandedTerms.Take(12))
            {
                var kwHits = await chunkQuery
                    .Where(c => c.Content.Contains(term))
                    .OrderBy(c => c.ChunkIndex)
                    .Take(k * 3)
                    .ToListAsync();
                foreach (var h in kwHits)
                    ids.Add(h.Id);
            }

            pool = ids.Count == 0
                ? []
                : await _db.Queryable<KnowledgeChunkEntity>()
                    .Where(c => ids.Contains(c.Id))
                    .ToListAsync();
        }

        if (!string.IsNullOrWhiteSpace(category) || tags is { Count: > 0 })
        {
            var docs = await _db.Queryable<KnowledgeDocumentEntity>()
                .Where(d => d.UserId == userId && d.SpaceId == spaceId)
                .ToListAsync();
            var allowed = docs.Where(d =>
            {
                if (!string.IsNullOrWhiteSpace(category) &&
                    !string.Equals(d.Category, category, StringComparison.OrdinalIgnoreCase))
                    return false;
                if (tags is { Count: > 0 })
                {
                    var docTags = DeserializeTags(d.TagsJson);
                    if (!tags.All(t => docTags.Any(dt => string.Equals(dt, t, StringComparison.OrdinalIgnoreCase))))
                        return false;
                }

                return true;
            }).Select(d => d.Id).ToHashSet();
            pool = pool.Where(c => allowed.Contains(c.DocumentId)).ToList();
            vectorHits = vectorHits.Where(h => allowed.Contains(h.DocumentId)).ToList();
        }

        var vectorScore = vectorHits.ToDictionary(h => h.ChunkId, h => h.Score);
        var wv = Math.Clamp(_options.FusionVectorWeight, 0, 1);
        var wt = Math.Clamp(_options.FusionTermWeight, 0, 1);
        var wSum = wv + wt;
        if (wSum <= 0) { wv = 0.45; wt = 0.55; wSum = 1; }
        wv /= wSum;
        wt /= wSum;

        // 第一轮：术语 + 向量融合
        var termById = new Dictionary<Guid, double>();
        var fusedById = new Dictionary<Guid, double>();
        foreach (var chunk in pool)
        {
            var scoreText = string.Join('\n', new[]
            {
                chunk.Content,
                chunk.HeadingPath ?? "",
                chunk.ProvenanceLabel ?? ""
            }.Where(s => !string.IsNullOrWhiteSpace(s)));
            var term = KnowledgeQueryAnalyzer.TermHitScore(scoreText, analysis);
            termById[chunk.Id] = term;
            vectorScore.TryGetValue(chunk.Id, out var vec);
            // 有向量：加权融合；无向量：术语分直接作为融合分（避免 wt 把纯关键词压到阈值下）
            var fused = vec > 0
                ? wv * vec + wt * term
                : term;
            fusedById[chunk.Id] = fused;
        }

        // 小节邻块扩展：病名只在标题块时，把后续辨证/方药块一并抬上来
        if (KnowledgeQueryAnalyzer.HasStrongAnchor(analysis))
        {
            var seeds = termById.Where(kv => kv.Value > 0).Select(kv => kv.Key).ToList();
            if (seeds.Count > 0)
            {
                var orderedLite = pool
                    .OrderBy(c => c.ChunkIndex)
                    .Select(c => new KnowledgeChunkEntityLite(c.Id, c.ChunkIndex, c.Content))
                    .ToList();
                var expanded = KnowledgeSectionHelper.ExpandSectionNeighbors(orderedLite, seeds);
                foreach (var id in expanded)
                {
                    if (!termById.TryGetValue(id, out var term) || term > 0) continue;
                    var seedTerm = seeds
                        .Where(s => termById.ContainsKey(s))
                        .Select(s => termById[s])
                        .DefaultIfEmpty(0.6)
                        .Max();
                    var seedFused = seeds
                        .Where(s => fusedById.ContainsKey(s))
                        .Select(s => fusedById[s])
                        .DefaultIfEmpty(0.7)
                        .Max();
                    var inherited = Math.Max(0.55, seedTerm * 0.85);
                    termById[id] = inherited;
                    vectorScore.TryGetValue(id, out var vec);
                    var neighborFused = vec > 0
                        ? wv * vec + wt * inherited
                        : inherited;
                    fusedById[id] = Math.Max(neighborFused, seedFused * 0.92);
                }
            }
        }

        var scored = new List<(KnowledgeChunkEntity Chunk, double Score, double Term, double Vec)>();
        foreach (var chunk in pool)
        {
            var term = termById.GetValueOrDefault(chunk.Id);
            vectorScore.TryGetValue(chunk.Id, out var vec);
            var fused = fusedById.GetValueOrDefault(chunk.Id);

            if (KnowledgeQueryAnalyzer.HasStrongAnchor(analysis) && term <= 0)
            {
                if (_options.NoTermHitKeepRatio <= 0)
                    continue;
                fused *= Math.Clamp(_options.NoTermHitKeepRatio, 0, 1);
            }

            if (term > 0 && analysis.EntityTerms.Count > 0)
            {
                var head = chunk.Content.Length <= 220 ? chunk.Content : chunk.Content[..220];
                if (analysis.EntityTerms.Any(t => head.Contains(t, StringComparison.OrdinalIgnoreCase)))
                    fused = Math.Min(1.0, fused + 0.1);
                else if (!analysis.EntityTerms.Any(t => chunk.Content.Contains(t, StringComparison.OrdinalIgnoreCase)))
                    // 仅同义词命中（如搜湿疹命中湿疮小节）：明显降权，主病种优先
                    fused = Math.Max(0, fused - 0.18);
            }

            if (fused < _options.MinFinalScore)
                continue;

            scored.Add((chunk, Math.Round(fused, 4), term, vec));
        }

        var ordered = scored
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Term)
            .ThenByDescending(x => x.Vec)
            .Take(k)
            .ToList();

        if (ordered.Count == 0) return [];

        ordered = await AttachSiblingExampleImagesAsync(ordered, maxExtra: Math.Clamp(k, 2, 8), ct);

        var chunkRows = ordered.Select(x => x.Chunk).ToList();
        var scoreMap = ordered.ToDictionary(x => x.Chunk.Id, x => x.Score);

        var parentIds = chunkRows
            .Where(c => c.ParentChunkId is not null)
            .Select(c => c.ParentChunkId!.Value)
            .Distinct()
            .ToList();
        var parents = parentIds.Count == 0
            ? new Dictionary<Guid, KnowledgeChunkEntity>()
            : (await _db.Queryable<KnowledgeChunkEntity>().Where(c => parentIds.Contains(c.Id)).ToListAsync())
                .ToDictionary(c => c.Id);

        var hits = new List<RetrievedHit>();
        foreach (var chunk in chunkRows)
        {
            var document = await _db.Queryable<KnowledgeDocumentEntity>().InSingleAsync(chunk.DocumentId);
            string? parentContent = null;
            if (chunk.ParentChunkId is Guid pid && parents.TryGetValue(pid, out var parent))
                parentContent = parent.Content;

            var isExampleImage = IsExampleImageChunk(chunk.Modality, chunk.AssetPath);
            var provenance = NormalizeExampleImageProvenance(chunk.ProvenanceLabel, isExampleImage);

            string contextContent;
            if (isExampleImage)
            {
                var parentClip = parentContent is null
                    ? null
                    : parentContent.Length > 500 ? parentContent[..500] + "…" : parentContent;
                contextContent =
                    $"【示例图片】{provenance ?? chunk.HeadingPath}\n【图注/描述】\n{chunk.Content}"
                    + (parentClip is null ? "" : $"\n【邻近正文】\n{parentClip}");
            }
            else if (parentContent is null)
            {
                contextContent = chunk.Content;
            }
            else
            {
                var parentClip = parentContent.Length > 800 ? parentContent[..800] + "…" : parentContent;
                contextContent =
                    $"【溯源】{provenance ?? chunk.HeadingPath}\n【命中片段】\n{chunk.Content}\n【父块摘要】\n{parentClip}";
            }

            var mapped = MapChunkItem(chunk, scoreMap[chunk.Id], parentContent);
            if (!string.IsNullOrWhiteSpace(provenance) && provenance != mapped.ProvenanceLabel)
            {
                mapped = mapped with { ProvenanceLabel = provenance };
            }

            hits.Add(new RetrievedHit(
                mapped,
                document?.Title ?? "文档",
                chunk.SourceId,
                scoreMap[chunk.Id],
                contextContent));
        }

        return hits;
    }

    /// <summary>
    /// 文本命中后挂上同父块的插图片段，便于问答引用返回示例图片。
    /// </summary>
    private async Task<List<(KnowledgeChunkEntity Chunk, double Score, double Term, double Vec)>> AttachSiblingExampleImagesAsync(
        List<(KnowledgeChunkEntity Chunk, double Score, double Term, double Vec)> ordered,
        int maxExtra,
        CancellationToken ct)
    {
        if (ordered.Count == 0 || maxExtra <= 0) return ordered;

        var parentIds = ordered
            .Where(x => x.Chunk.ParentChunkId is not null)
            .Select(x => x.Chunk.ParentChunkId!.Value)
            .Distinct()
            .ToList();
        if (parentIds.Count == 0) return ordered;

        var existingIds = ordered.Select(x => x.Chunk.Id).ToHashSet();
        var siblingCandidates = await _db.Queryable<KnowledgeChunkEntity>()
            .Where(c => c.ParentChunkId != null && parentIds.Contains(c.ParentChunkId.Value))
            .Where(c => c.ChunkRole == null || c.ChunkRole == "child")
            .ToListAsync();
        var siblings = siblingCandidates
            .Where(c => !string.IsNullOrWhiteSpace(c.AssetPath))
            .Where(c => string.Equals(c.Modality, "image", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(c.Modality, "ocr", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (siblings.Count == 0) return ordered;

        var result = new List<(KnowledgeChunkEntity Chunk, double Score, double Term, double Vec)>(ordered.Count + maxExtra);
        var extraCount = 0;
        foreach (var hit in ordered)
        {
            result.Add(hit);
            if (extraCount >= maxExtra) continue;
            if (hit.Chunk.ParentChunkId is not Guid pid) continue;

            // 命中本身已是图则不再挂兄弟图
            if (IsExampleImageChunk(hit.Chunk.Modality, hit.Chunk.AssetPath)) continue;

            var imgs = siblings
                .Where(s => s.ParentChunkId == pid && !existingIds.Contains(s.Id))
                .OrderBy(s => s.ChunkIndex)
                .Take(2);

            foreach (var img in imgs)
            {
                existingIds.Add(img.Id);
                result.Add((img, Math.Max(0.05, hit.Score - 0.02), hit.Term, hit.Vec));
                extraCount++;
                if (extraCount >= maxExtra) break;
            }
        }

        return result;
    }

    private static bool IsExampleImageChunk(string? modality, string? assetPath) =>
        !string.IsNullOrWhiteSpace(assetPath)
        || string.Equals(modality, "image", StringComparison.OrdinalIgnoreCase)
        || string.Equals(modality, "ocr", StringComparison.OrdinalIgnoreCase);

    private static string? NormalizeExampleImageProvenance(string? label, bool isExampleImage)
    {
        if (!isExampleImage) return label;
        if (string.IsNullOrWhiteSpace(label)) return "示例图片";

        var t = label.Trim();
        t = t.Replace("插图/OCR", "示例图片", StringComparison.Ordinal);
        t = t.Replace("· 插图", "· 示例图片", StringComparison.Ordinal);
        if (t.EndsWith("插图", StringComparison.Ordinal))
            t = t[..^2] + "示例图片";
        if (!t.Contains("示例图片", StringComparison.Ordinal))
            t = t + " · 示例图片";
        return t;
    }

    private sealed record ResolvedAnswerLlm(
        ILLMClient Client,
        string DisplayLabel,
        bool IsRemote,
        string? LocalModel);

    private async Task<string> GenerateAnswerAsync(
        string question,
        List<RetrievedHit> hits,
        string? graphContext,
        ResolvedAnswerLlm answerLlm,
        CancellationToken ct,
        IReadOnlyList<KnowledgeChatTurn>? history = null)
    {
        var prompt = BuildAnswerPrompt(question, hits, graphContext, history);
        var hasStructured = KnowledgeEvidenceFidelity.EvidenceHasStructuredFacts(
            hits.Select(h => h.ContextContent ?? h.Chunk.Content ?? ""));
        var modelArg = answerLlm.IsRemote ? null : answerLlm.LocalModel;
        return await answerLlm.Client.SendAsync(
            prompt, false, ct, model: modelArg, temperature: hasStructured ? 0.1 : 0.3, maxTokens: 3200);
    }

    private async Task<string> GenerateBriefAsync(
        string question,
        List<RetrievedHit> hits,
        string? graphContext,
        ResolvedAnswerLlm answerLlm,
        CancellationToken ct,
        IReadOnlyList<KnowledgeChatTurn>? history = null)
    {
        var prompt = BuildBriefPrompt(question, hits, graphContext, history);
        var modelArg = answerLlm.IsRemote ? null : answerLlm.LocalModel;
        return await answerLlm.Client.SendAsync(
            prompt, false, ct, model: modelArg, temperature: 0.3, maxTokens: 3600);
    }

    /// <summary>
    /// 空选 = 系统「知识库」用途（远程优先，否则本地）；
    /// 选中 Ollama 模型名 = 本轮强制本地覆盖。
    /// </summary>
    private async Task<ResolvedAnswerLlm> ResolveAnswerLlmAsync(
        Guid userId, string mode, string? requested, CancellationToken ct)
    {
        var allowOverride = string.Equals(mode, "answer", StringComparison.OrdinalIgnoreCase);
        var name = allowOverride ? (requested ?? "").Trim() : "";

        if (string.IsNullOrWhiteSpace(name) ||
            string.Equals(name, "__system__", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "system", StringComparison.OrdinalIgnoreCase))
        {
            var resolved = await _modelRouter.ResolveWithInfoAsync(userId, ModelPurpose.Knowledge, ct);
            if (resolved.IsRemote)
            {
                return new ResolvedAnswerLlm(
                    resolved.Client,
                    $"{resolved.ProviderName}/{resolved.ModelName}",
                    true,
                    null);
            }

            var localModel = !string.IsNullOrWhiteSpace(_options.AnswerModel)
                ? _options.AnswerModel.Trim()
                : resolved.ModelName;
            return new ResolvedAnswerLlm(_llm, $"Ollama/{localModel}", false, localModel);
        }

        IReadOnlyList<string> models;
        try
        {
            models = await _embedding.GetModelsAsync(ct);
        }
        catch
        {
            models = [];
        }

        if (models.Count > 0 &&
            !models.Any(m => string.Equals(m, name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException(
                $"模型「{name}」不在本机 Ollama 列表中。请清空选择以使用系统「知识库」远程配置，或先 ollama pull。");

        return new ResolvedAnswerLlm(_llm, $"Ollama/{name}", false, name);
    }

    private static (string? Thinking, string Answer) SplitThinking(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return (null, "");

        // <think>...</think> or <thinking>...</thinking>
        var patterns = new[]
        {
            (System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline,
                @"<think>(.*?)</think>"),
            (System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline,
                @"<thinking>(.*?)</thinking>")
        };

        foreach (var (opts, pattern) in patterns)
        {
            var m = System.Text.RegularExpressions.Regex.Match(raw, pattern, opts);
            if (!m.Success) continue;
            var thinking = m.Groups[1].Value.Trim();
            var answer = System.Text.RegularExpressions.Regex.Replace(raw, pattern, "", opts).Trim();
            return (string.IsNullOrWhiteSpace(thinking) ? null : thinking, answer);
        }

        return (null, raw.Trim());
    }

    private async Task<IReadOnlyList<KnowledgeCategoryHint>> LoadCategoryHintsAsync(
        Guid userId, Guid spaceId, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        await EnsureUncategorizedAsync(userId, spaceId, ct);
        var list = await _db.Queryable<KnowledgeCategoryEntity>()
            .Where(c => c.UserId == userId && c.SpaceId == spaceId && c.IsActive)
            .OrderBy(c => c.Sort)
            .ToListAsync();
        return list.Select(c => new KnowledgeCategoryHint(c.Id, c.Name)).ToList();
    }

    private (string? Category, string Source) ResolveEffectiveCategory(
        string? requestCategory, KnowledgeRefinedQuery refined)
    {
        if (!string.IsNullOrWhiteSpace(requestCategory))
            return (requestCategory.Trim(), "用户指定");

        var name = refined.CategoryName?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            return (null, "未指定·全空间");

        // 「未分类」不作硬过滤：否则已挂真实类别的资料会被整批滤掉
        if (string.Equals(name, "未分类", StringComparison.OrdinalIgnoreCase))
            return (null, "AI未分类·全空间");

        var conf = refined.CategoryConfidence ?? 0;
        var min = Math.Clamp(_options.AutoCategoryMinConfidence, 0, 1);
        if (conf < min)
            return (null, $"AI低置信({conf:0.##}<{min:0.##})·全空间");

        return (name, $"AI({conf:0.##})");
    }

    /// <summary>自动归类过滤后若无命中，回退全空间检索，避免误分类漏检。</summary>
    private async Task<(List<RetrievedHit> Hits, string? AppliedCategory, string CategoryNote)> RetrieveWithAutoCategoryFallbackAsync(
        Guid userId,
        Guid spaceId,
        string query,
        string? category,
        string categorySource,
        IReadOnlyList<string>? tags,
        int? topK,
        CancellationToken ct,
        KnowledgeRefinedQuery? refined)
    {
        var hits = await RetrieveAsync(userId, spaceId, query, category, tags, topK, ct, refined);
        var userPinned = categorySource.StartsWith("用户指定", StringComparison.Ordinal);
        if (hits.Count > 0
            || userPinned
            || string.IsNullOrWhiteSpace(category)
            || !_options.AutoCategoryEmptyFallback)
        {
            return (hits, category, categorySource);
        }

        var fallback = await RetrieveAsync(userId, spaceId, query, null, tags, topK, ct, refined);
        return (fallback, null, $"{categorySource}→空结果回退全空间({fallback.Count})");
    }

    private static string DescribeRefine(KnowledgeRefinedQuery refined)
    {
        var parts = new List<string>();
        if (refined.UsedAi) parts.Add("AI");
        else if (!string.IsNullOrWhiteSpace(refined.Error)) parts.Add($"规则兜底:{refined.Error}");
        else parts.Add("规则");

        if (!string.IsNullOrWhiteSpace(refined.Rewritten) &&
            !string.Equals(refined.Rewritten, refined.Raw, StringComparison.Ordinal))
            parts.Add($"改写「{TruncateDetail(refined.Rewritten, 24)}」");

        if (refined.Entities.Count > 0)
            parts.Add("实体:" + string.Join('、', refined.Entities.Take(4)));
        if (refined.Intents.Count > 0)
            parts.Add("意图:" + string.Join('、', refined.Intents.Take(3)));
        if (refined.Synonyms.Count > 0)
            parts.Add("同义:" + string.Join('、', refined.Synonyms.Take(3)));

        return string.Join(" · ", parts);
    }

    private static string TruncateDetail(string text, int max)
    {
        text = text.Trim();
        return text.Length <= max ? text : text[..max] + "…";
    }

    private static IReadOnlyList<KnowledgeChatTurn> NormalizeAskHistory(IReadOnlyList<KnowledgeChatTurn>? history)
    {
        if (history is null || history.Count == 0) return [];
        var list = new List<KnowledgeChatTurn>();
        foreach (var turn in history.TakeLast(6))
        {
            var role = (turn.Role ?? "").Trim().ToLowerInvariant();
            if (role is not ("user" or "assistant")) continue;
            var content = (turn.Content ?? "").Trim();
            if (content.Length == 0) continue;
            if (role == "assistant" && content.Length > 800)
                content = content[..800] + "…";
            else if (content.Length > 500)
                content = content[..500] + "…";
            list.Add(new KnowledgeChatTurn(role, content));
        }

        return list;
    }

    private static void AppendHistoryBlock(StringBuilder sb, IReadOnlyList<KnowledgeChatTurn>? history)
    {
        if (history is null || history.Count == 0) return;
        sb.AppendLine("最近对话上下文（用于理解指代与追问，作答仍须以参考片段为准，不可编造）：");
        foreach (var t in history)
        {
            var label = string.Equals(t.Role, "user", StringComparison.OrdinalIgnoreCase) ? "用户" : "助手";
            sb.AppendLine($"{label}：{t.Content}");
        }

        sb.AppendLine();
    }

    private static string BuildAnswerPrompt(
        string question,
        List<RetrievedHit> hits,
        string? graphContext,
        IReadOnlyList<KnowledgeChatTurn>? history = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine("你是严谨的知识库问答助手。只能依据给定片段与图谱上下文作答，引用格式使用 [1][2]（仅对应「参考片段」）。禁止编造片段中没有的事实；若某细节证据不足，请明确写「片段未覆盖」，不要省略已知要点。");
        sb.AppendLine("回答要求：");
        sb.AppendLine("1. 尽量保留原文中的关键数据、单位、条款/章节编号、专有名词与步骤顺序，不要压成空泛三句话。");
        sb.AppendLine("2. 按要点分条展开（可用短段落或编号列表），覆盖与问题相关的全部可用证据。");
        sb.AppendLine("3. 图谱中的实体/关系不要用 [n] 编号引用；可在答末用「实体：… / 关系：…」简要附言。");
        sb.AppendLine("4. 关键结论后标注引用编号，并尽量复述该片段的溯源标签（章节/页码/时间码/示例图片），例如「见 [1]《报告》第3章 · 示例图片」。");
        sb.AppendLine("5. 若参考片段与用户问题的核心对象（如病名）明显不符，应说明「检索未命中相关片段」，不要用其它病种内容硬答。");
        sb.AppendLine("6. 【结构化证据硬约束】若片段含清单/参数/规格/条款/配方等「名称+数值+单位」或分条列举：");
        sb.AppendLine("   - 必须原文照录相关条目与数值单位，禁止删减大半、合并改写、擅自改数字。");
        sb.AppendLine("   - 禁止为条目添加片段中没有的解释、功效、建议或行业通识；没有就写「片段未覆盖」。");
        sb.AppendLine("   - 完整列表/参数块建议单独成段整段抄写，不要只挑「看起来重要」的几项。");
        sb.AppendLine("7. 若存在对话上下文，当前问题可能是追问：请结合上文理解指代，但证据仍只能来自本轮参考片段。");
        sb.AppendLine("8. 若参考片段标注【示例图片】或溯源含「示例图片」：引用时写「见 [n] 示例图片」，并简述图注要点；读者可在引用证据中查看原图。");
        sb.AppendLine("9. 若提供了【知识图谱子图】：可用其串联碎片信息，但图谱结论必须能落到参考片段 `[n]`；无对应片段时写「片段未覆盖」，禁止只凭图谱编造细节。");
        sb.AppendLine();
        AppendHistoryBlock(sb, history);
        sb.AppendLine($"当前用户问题：{question}");
        sb.AppendLine();
        if (!string.IsNullOrWhiteSpace(graphContext))
        {
            sb.AppendLine(graphContext);
            sb.AppendLine();
        }

        sb.AppendLine("参考片段：");
        if (hits.Count == 0)
            sb.AppendLine("（无相关片段。请明确告知未检索到与问题匹配的资料，不要编造，也不要用无关内容凑答。）");
        for (var i = 0; i < hits.Count; i++)
        {
            var label = hits[i].Chunk.ProvenanceLabel;
            sb.AppendLine($"[{i + 1}] 标题：{hits[i].Title}" + (string.IsNullOrWhiteSpace(label) ? "" : $"｜溯源：{label}"));
            sb.AppendLine(hits[i].ContextContent ?? hits[i].Chunk.Content);
            sb.AppendLine();
        }

        sb.AppendLine("请用中文详细作答；关键结论与数据后标注引用编号（若有片段），并带上溯源信息。涉及结构化清单/参数时以原文完整照录为准。");
        return sb.ToString();
    }

    private static string BuildBriefPrompt(
        string question,
        List<RetrievedHit> hits,
        string? graphContext,
        IReadOnlyList<KnowledgeChatTurn>? history = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine("你是资料梳理助手。根据片段与图谱上下文输出 Markdown：");
        sb.AppendLine("1) 大纲（三级标题）2) 要点摘要 3) 证据列表（每条对应 [n] 引用；配图写明「示例图片」）4) 可选：实体/关系附言");
        sb.AppendLine("只能依据给定材料，禁止编造。图谱内容不要伪造成 [n] 引用。");
        sb.AppendLine("若材料含清单/参数/规格/条款/配方等结构化内容：必须完整照录条目与数值单位，禁止删减/改数/添加原文没有的解释。");
        sb.AppendLine("若片段为【示例图片】，证据列表中标注「示例图片」并简述图注。");
        sb.AppendLine("若有【知识图谱子图】，可用来组织大纲，但证据列表仍须对应参考片段 [n]。");
        AppendHistoryBlock(sb, history);
        sb.AppendLine($"主题/问题：{question}");
        sb.AppendLine();
        if (!string.IsNullOrWhiteSpace(graphContext))
        {
            sb.AppendLine(graphContext);
            sb.AppendLine();
        }

        for (var i = 0; i < hits.Count; i++)
        {
            var label = hits[i].Chunk.ProvenanceLabel;
            sb.AppendLine($"[{i + 1}] {hits[i].Title}" + (string.IsNullOrWhiteSpace(label) ? "" : $"｜{label}"));
            sb.AppendLine(hits[i].ContextContent ?? hits[i].Chunk.Content);
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private async Task DeleteSourceInternalAsync(KnowledgeSourceEntity source, CancellationToken ct)
    {
        await _vectors.DeleteBySourceAsync(source.UserId, source.Id, ct);
        await _graphStore.DeleteBySourceAsync(source.UserId, source.Id, ct);
        await _db.Deleteable<KnowledgeRelationEdge>().Where(r => r.SourceId == source.Id).ExecuteCommandAsync();
        await _db.Deleteable<KnowledgeEntityNode>().Where(e => e.SourceId == source.Id).ExecuteCommandAsync();
        await _db.Deleteable<KnowledgeExtractJobEntity>().Where(j => j.SourceId == source.Id).ExecuteCommandAsync();
        var docs = await _db.Queryable<KnowledgeDocumentEntity>().Where(d => d.SourceId == source.Id).ToListAsync();
        foreach (var d in docs)
            await _db.Deleteable<KnowledgeChunkEntity>().Where(c => c.DocumentId == d.Id).ExecuteCommandAsync();
        await _db.Deleteable<KnowledgeDocumentEntity>().Where(d => d.SourceId == source.Id).ExecuteCommandAsync();
        await _db.Deleteable<KnowledgeJobEntity>().Where(j => j.SourceId == source.Id).ExecuteCommandAsync();
        await _db.Deleteable(source).ExecuteCommandAsync();
        if (!string.IsNullOrWhiteSpace(source.StoragePath))
        {
            var dir = Path.GetDirectoryName(source.StoragePath);
            if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
            {
                try { Directory.Delete(dir, true); } catch { /* ignore */ }
            }
        }
    }

    private async Task<KnowledgeJobSummary> EnqueueIngestJobAsync(
        Guid userId, Guid spaceId, Guid sourceId, CancellationToken ct, int jobType = KnowledgeJobType.Ingest)
    {
        var job = new KnowledgeJobEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SpaceId = spaceId,
            SourceId = sourceId,
            JobType = jobType,
            Status = KnowledgeJobStatus.Pending,
            Progress = 0,
            CurrentStep = "queued",
            CreatedAt = DateTime.UtcNow
        };
        await _db.Insertable(job).ExecuteCommandAsync();
        return MapJob(job);
    }

    private void EnsureHostAllowed(string host)
    {
        host = host.Trim().ToLowerInvariant();
        var allow = (_options.UrlHostAllowlist ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(h => h.ToLowerInvariant())
            .ToList();
        if (allow.Count == 0) return; // 空白名单：单页 URL 允许任意公网主机；爬虫站点创建时仍记录 AllowedHost 自限
        if (!allow.Any(a => host == a || host.EndsWith("." + a, StringComparison.Ordinal)))
            throw new InvalidOperationException($"主机 {host} 不在 UrlHostAllowlist 白名单中。");
    }

    private async Task<KnowledgeSpaceEntity> RequireSpaceAsync(Guid userId, Guid spaceId, CancellationToken ct)
    {
        var space = await _db.Queryable<KnowledgeSpaceEntity>()
            .FirstAsync(s => s.Id == spaceId && s.UserId == userId);
        if (space is null)
            throw new InvalidOperationException("知识空间不存在。");
        return space;
    }

    private async Task<KnowledgeSpaceItem> MapSpaceAsync(KnowledgeSpaceEntity space, CancellationToken ct)
    {
        var sources = await _db.Queryable<KnowledgeSourceEntity>()
            .Where(s => s.SpaceId == space.Id)
            .Select(s => new { s.Status })
            .ToListAsync();
        return new KnowledgeSpaceItem(
            space.Id,
            space.Name,
            space.Description,
            space.OntologyCode,
            sources.Count,
            sources.Count(s => s.Status == KnowledgeSourceStatus.Ready),
            space.CreatedAt,
            space.UpdatedAt);
    }

    private async Task<KnowledgeSourceItem> MapSourceAsync(KnowledgeSourceEntity source, CancellationToken ct)
    {
        var doc = await _db.Queryable<KnowledgeDocumentEntity>()
            .Where(d => d.SourceId == source.Id)
            .OrderBy(d => d.CreatedAt, OrderByType.Desc)
            .FirstAsync();

        var parentCount = 0;
        var childCount = 0;
        if (doc is not null)
        {
            parentCount = await _db.Queryable<KnowledgeChunkEntity>()
                .CountAsync(c => c.DocumentId == doc.Id && c.ChunkRole == "parent");
            childCount = await _db.Queryable<KnowledgeChunkEntity>()
                .CountAsync(c => c.DocumentId == doc.Id && c.ChunkRole == "child");
            if (parentCount == 0 && childCount == 0 && doc.ChunkCount > 0)
                childCount = doc.ChunkCount;
        }

        return new KnowledgeSourceItem(
            source.Id,
            source.SpaceId,
            source.SourceType,
            source.Title,
            source.OriginalFileName,
            source.SourceUrl,
            source.MimeType,
            source.Status,
            StatusLabel(source.Status),
            source.WordCount,
            doc?.Category,
            DeserializeTags(doc?.TagsJson),
            doc?.Summary,
            source.LastError,
            doc?.Id,
            doc?.ChunkCount ?? 0,
            source.GraphExtractStatus,
            GraphExtractStatusLabel(source.GraphExtractStatus),
            source.GraphEntityCount,
            source.GraphRelationCount,
            source.CreatedAt,
            source.UpdatedAt,
            source.ParseEngine,
            source.PrimaryModality,
            parentCount,
            childCount,
            source.CategoryId ?? doc?.CategoryId);
    }

    private static KnowledgeJobSummary MapJob(KnowledgeJobEntity job) =>
        new(job.Id, job.SpaceId, job.SourceId, job.JobType, job.Status, job.Progress, job.CurrentStep, job.ErrorMessage, job.CreatedAt, job.CompletedAt);

    private static KnowledgeCrawlSiteItem MapCrawl(KnowledgeCrawlSiteEntity e, string? categoryName = null) =>
        new(e.Id, e.SpaceId, e.SeedUrl, e.AllowedHost, e.MaxDepth, e.MaxPages, e.IsEnabled, e.LastCrawledAt, e.CreatedAt, e.CategoryId, categoryName);

    private static KnowledgeChunkItem MapChunkItem(KnowledgeChunkEntity c, double? score, string? parentContent) =>
        new(
            c.Id,
            c.DocumentId,
            c.ChunkIndex,
            c.Content,
            c.Summary,
            c.Anchor,
            score,
            c.ParentChunkId,
            c.ChunkRole,
            c.Modality,
            c.Lane,
            c.HeadingPath,
            c.Page,
            c.Slide,
            c.StartMs,
            c.EndMs,
            c.AssetPath,
            c.ProvenanceLabel,
            parentContent);

    private static KnowledgeAskCitation ToCitation(int index, RetrievedHit hit)
    {
        var isExample = IsExampleImageChunk(hit.Chunk.Modality, hit.Chunk.AssetPath);
        var provenance = NormalizeExampleImageProvenance(hit.Chunk.ProvenanceLabel, isExample);
        return new(
            index,
            hit.Chunk.Id,
            hit.Chunk.DocumentId,
            hit.SourceId,
            hit.Title,
            hit.Chunk.Content.Length > 280 ? hit.Chunk.Content[..280] + "…" : hit.Chunk.Content,
            hit.Score,
            hit.Chunk.Anchor,
            provenance,
            hit.Chunk.Modality,
            hit.Chunk.HeadingPath,
            hit.Chunk.Page,
            hit.Chunk.StartMs,
            hit.Chunk.EndMs,
            hit.Chunk.AssetPath,
            hit.Chunk.ParentChunkId,
            hit.Chunk.ParentContent);
    }

    private static string StatusLabel(int status) => status switch
    {
        KnowledgeSourceStatus.Pending => "Pending",
        KnowledgeSourceStatus.Parsing => "Parsing",
        KnowledgeSourceStatus.Extracting => "Extracting",
        KnowledgeSourceStatus.Indexing => "Indexing",
        KnowledgeSourceStatus.Ready => "Ready",
        KnowledgeSourceStatus.Failed => "Failed",
        _ => "Unknown"
    };

    private static List<string> DeserializeTags(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static int CountOccurrences(string text, string keyword)
    {
        if (string.IsNullOrEmpty(keyword)) return 0;
        var count = 0;
        var idx = 0;
        while ((idx = text.IndexOf(keyword, idx, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            count++;
            idx += keyword.Length;
        }

        return count;
    }

    private sealed record RetrievedHit(
        KnowledgeChunkItem Chunk,
        string Title,
        Guid SourceId,
        double Score,
        string? ContextContent = null);
}

internal static class KnowledgeJson
{
    public static readonly JsonSerializerOptions Camel = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
}
