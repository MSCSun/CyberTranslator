using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Business.Knowledge.Abstractions;
using System.Text;
using System.Text.Json;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Business.Knowledge.Models;
using SqlSugar;

namespace CyberTranslator.Business.Knowledge.Services;

public sealed partial class KnowledgeService
{
    public async Task ProcessPendingGraphExtractJobsAsync(CancellationToken ct)
    {
        if (!_options.Graph.Enabled) return;

        var jobs = await _db.Queryable<KnowledgeExtractJobEntity>()
            .Where(j => j.Status == KnowledgeExtractJobStatus.Pending)
            .OrderBy(j => j.CreatedAt)
            .Take(2)
            .ToListAsync();

        foreach (var job in jobs)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await RunGraphExtractJobAsync(job, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Graph extract job {JobId} failed", job.Id);
                job.Status = KnowledgeExtractJobStatus.Failed;
                job.ErrorMessage = ex.Message;
                job.CurrentStep = "failed";
                job.CompletedAt = DateTime.UtcNow;
                job.UpdatedAt = DateTime.UtcNow;
                await _db.Updateable(job).ExecuteCommandAsync();

                var source = await _db.Queryable<KnowledgeSourceEntity>().InSingleAsync(job.SourceId);
                if (source is not null)
                {
                    source.GraphExtractStatus = KnowledgeGraphExtractStatus.Failed;
                    source.UpdatedAt = DateTime.UtcNow;
                    await _db.Updateable(source).ExecuteCommandAsync();
                }
            }
        }
    }

    public async Task<KnowledgeExtractJobSummary> EnqueueGraphExtractAsync(Guid userId, Guid sourceId, CancellationToken ct)
    {
        if (!_options.Graph.Enabled)
            throw new InvalidOperationException("图谱功能未启用（Knowledge:Graph:Enabled=false）。");

        var source = await _db.Queryable<KnowledgeSourceEntity>()
            .FirstAsync(s => s.Id == sourceId && s.UserId == userId)
            ?? throw new InvalidOperationException("来源不存在。");
        if (source.Status != KnowledgeSourceStatus.Ready)
            throw new InvalidOperationException("请先等待资料入库 Ready 后再做深度抽取。");

        var doc = await _db.Queryable<KnowledgeDocumentEntity>()
            .Where(d => d.SourceId == sourceId)
            .OrderBy(d => d.CreatedAt, OrderByType.Desc)
            .FirstAsync();
        if (doc is null)
            throw new InvalidOperationException("文档尚未解析完成。");

        var pending = await _db.Queryable<KnowledgeExtractJobEntity>()
            .AnyAsync(j => j.SourceId == sourceId
                           && (j.Status == KnowledgeExtractJobStatus.Pending || j.Status == KnowledgeExtractJobStatus.Running));
        if (pending)
            throw new InvalidOperationException("该资料已有进行中的抽取任务。");

        var job = new KnowledgeExtractJobEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SpaceId = source.SpaceId,
            SourceId = sourceId,
            DocumentId = doc.Id,
            Status = KnowledgeExtractJobStatus.Pending,
            Progress = 0,
            CurrentStep = "queued",
            CreatedAt = DateTime.UtcNow
        };
        await _db.Insertable(job).ExecuteCommandAsync();

        source.GraphExtractStatus = KnowledgeGraphExtractStatus.Pending;
        source.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(source).ExecuteCommandAsync();

        return MapExtractJob(job);
    }

    public async Task<KnowledgeOntologyItem> GetOntologyAsync(Guid userId, Guid spaceId, CancellationToken ct)
    {
        var space = await RequireSpaceAsync(userId, spaceId, ct);
        var onto = await EnsureOntologyAsync(userId, space, ct);

        return new KnowledgeOntologyItem(
            onto.Code,
            onto.Name,
            DeserializeStringList(onto.EntityTypesJson),
            DeserializeStringList(onto.RelationTypesJson),
            DeserializeStringList(onto.FieldHintsJson));
    }

    public Task<IReadOnlyList<KnowledgeOntologyItem>> ListOntologyTemplatesAsync()
    {
        IReadOnlyList<KnowledgeOntologyItem> items = KnowledgeOntologyDefaults.All
            .Select(t => new KnowledgeOntologyItem(t.Code, t.Name, t.EntityTypes, t.RelationTypes, t.FieldHints))
            .ToList();
        return Task.FromResult(items);
    }

    public async Task<IReadOnlyList<KnowledgeEntityItem>> ListEntitiesAsync(
        Guid userId, Guid spaceId, string? q, string? type, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        var query = _db.Queryable<KnowledgeEntityNode>()
            .Where(e => e.UserId == userId && e.SpaceId == spaceId);
        if (!string.IsNullOrWhiteSpace(type))
            query = query.Where(e => e.Type == type);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(e => e.Name.Contains(q.Trim()));

        var rows = await query.OrderBy(e => e.Name).Take(100).ToListAsync();
        var ids = rows.Select(r => r.Id).ToList();
        var relCounts = ids.Count == 0
            ? new Dictionary<Guid, int>()
            : (await _db.Queryable<KnowledgeRelationEdge>()
                    .Where(r => ids.Contains(r.FromEntityId) || ids.Contains(r.ToEntityId))
                    .ToListAsync())
                .SelectMany(r => new[] { r.FromEntityId, r.ToEntityId })
                .GroupBy(x => x)
                .ToDictionary(g => g.Key, g => g.Count());

        return rows.Select(e => MapEntity(e, relCounts.GetValueOrDefault(e.Id))).ToList();
    }

    public async Task<IReadOnlyList<KnowledgeNeighborItem>> ListNeighborsAsync(
        Guid userId, Guid entityId, CancellationToken ct)
    {
        var entity = await _db.Queryable<KnowledgeEntityNode>()
            .FirstAsync(e => e.Id == entityId && e.UserId == userId)
            ?? throw new InvalidOperationException("实体不存在。");

        var rels = await _db.Queryable<KnowledgeRelationEdge>()
            .Where(r => r.UserId == userId && (r.FromEntityId == entityId || r.ToEntityId == entityId))
            .Take(50)
            .ToListAsync();
        var otherIds = rels.Select(r => r.FromEntityId == entityId ? r.ToEntityId : r.FromEntityId).Distinct().ToList();
        var others = otherIds.Count == 0
            ? new Dictionary<Guid, KnowledgeEntityNode>()
            : (await _db.Queryable<KnowledgeEntityNode>().Where(e => otherIds.Contains(e.Id)).ToListAsync())
                .ToDictionary(e => e.Id);

        var result = new List<KnowledgeNeighborItem>();
        foreach (var r in rels)
        {
            var otherId = r.FromEntityId == entityId ? r.ToEntityId : r.FromEntityId;
            if (!others.TryGetValue(otherId, out var other)) continue;
            result.Add(new KnowledgeNeighborItem(
                r.Id,
                r.Type,
                r.FromEntityId == entityId ? "out" : "in",
                MapEntity(other, 0)));
        }

        return result;
    }

    public async Task<KnowledgeGraphView> GetSpaceGraphAsync(
        Guid userId,
        Guid spaceId,
        string? q,
        string? type,
        int? limit,
        CancellationToken ct)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        var maxNodes = Math.Clamp(limit ?? 200, 20, 500);

        var query = _db.Queryable<KnowledgeEntityNode>()
            .Where(e => e.UserId == userId && e.SpaceId == spaceId);
        if (!string.IsNullOrWhiteSpace(type))
            query = query.Where(e => e.Type == type);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(e => e.Name.Contains(q.Trim()));

        var totalNodes = await query.CountAsync();
        var rows = await query.OrderBy(e => e.Name).Take(maxNodes).ToListAsync();
        var ids = rows.Select(r => r.Id).ToHashSet();

        var rels = ids.Count == 0
            ? new List<KnowledgeRelationEdge>()
            : await _db.Queryable<KnowledgeRelationEdge>()
                .Where(r => r.UserId == userId
                            && r.SpaceId == spaceId
                            && ids.Contains(r.FromEntityId)
                            && ids.Contains(r.ToEntityId))
                .Take(maxNodes * 4)
                .ToListAsync();

        var degree = new Dictionary<Guid, int>();
        foreach (var r in rels)
        {
            degree[r.FromEntityId] = degree.GetValueOrDefault(r.FromEntityId) + 1;
            degree[r.ToEntityId] = degree.GetValueOrDefault(r.ToEntityId) + 1;
        }

        var nodes = rows
            .Select(e => new KnowledgeGraphNodeItem(
                e.Id,
                e.Type,
                e.Name,
                e.SourceId,
                degree.GetValueOrDefault(e.Id),
                MapEntity(e, 0).Props))
            .ToList();

        var edges = rels
            .Select(r => new KnowledgeGraphEdgeItem(r.Id, r.Type, r.FromEntityId, r.ToEntityId, r.SourceId))
            .ToList();

        return new KnowledgeGraphView(
            spaceId,
            nodes.Count,
            edges.Count,
            totalNodes > nodes.Count,
            "sql",
            nodes,
            edges);
    }

    public async Task<KnowledgeGraphStatusItem> GetGraphStatusAsync(CancellationToken ct)
    {
        var g = _options.Graph;
        if (!g.Enabled)
        {
            return new KnowledgeGraphStatusItem(false, g.Provider, false, g.HttpUri, "图谱功能已关闭");
        }

        if (!string.Equals(g.Provider, "Neo4j", StringComparison.OrdinalIgnoreCase))
        {
            return new KnowledgeGraphStatusItem(true, g.Provider, false, g.HttpUri, "当前为 SqlOnly，未连接 Neo4j");
        }

        var (ok, err) = await _graphStore.PingAsync(ct);
        return new KnowledgeGraphStatusItem(true, g.Provider, ok, g.HttpUri, err);
    }

    public async Task<KnowledgeGraphSyncResult> SyncSpaceGraphToNeo4jAsync(
        Guid userId, Guid spaceId, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        if (!_options.Graph.Enabled)
            throw new InvalidOperationException("图谱功能已关闭。");
        if (!string.Equals(_options.Graph.Provider, "Neo4j", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("请将 Knowledge:Graph:Provider 设为 Neo4j。");

        var (ok, err) = await _graphStore.PingAsync(ct);
        if (!ok)
            throw new InvalidOperationException($"Neo4j 不可达：{err}");

        var entities = await _db.Queryable<KnowledgeEntityNode>()
            .Where(e => e.UserId == userId && e.SpaceId == spaceId)
            .ToListAsync();
        var relations = await _db.Queryable<KnowledgeRelationEdge>()
            .Where(r => r.UserId == userId && r.SpaceId == spaceId)
            .ToListAsync();

        await _graphStore.SyncSpaceAsync(userId, spaceId, entities, relations, ct);
        return new KnowledgeGraphSyncResult(
            spaceId,
            entities.Count,
            relations.Count,
            true,
            $"已同步 {entities.Count} 实体 / {relations.Count} 关系到 Neo4j");
    }

    private async Task RunGraphExtractJobAsync(KnowledgeExtractJobEntity job, CancellationToken ct)
    {
        job.Status = KnowledgeExtractJobStatus.Running;
        job.Progress = 0.1;
        job.CurrentStep = "loading";
        job.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(job).ExecuteCommandAsync();

        var source = await _db.Queryable<KnowledgeSourceEntity>().InSingleAsync(job.SourceId)
                     ?? throw new InvalidOperationException("Source missing.");
        source.GraphExtractStatus = KnowledgeGraphExtractStatus.Running;
        await _db.Updateable(source).ExecuteCommandAsync();

        var space = await RequireSpaceAsync(job.UserId, job.SpaceId, ct);
        var ontologyEntity = await EnsureOntologyAsync(job.UserId, space, ct);
        var template = new OntologyTemplate(
            ontologyEntity.Code,
            ontologyEntity.Name,
            DeserializeStringList(ontologyEntity.EntityTypesJson),
            DeserializeStringList(ontologyEntity.RelationTypesJson),
            DeserializeStringList(ontologyEntity.FieldHintsJson));

        var doc = job.DocumentId is Guid did
            ? await _db.Queryable<KnowledgeDocumentEntity>().InSingleAsync(did)
            : await _db.Queryable<KnowledgeDocumentEntity>()
                .Where(d => d.SourceId == job.SourceId)
                .OrderBy(d => d.CreatedAt, OrderByType.Desc)
                .FirstAsync();
        if (doc is null) throw new InvalidOperationException("Document missing.");

        var chunks = await _db.Queryable<KnowledgeChunkEntity>()
            .Where(c => c.SourceId == job.SourceId)
            .OrderBy(c => c.ChunkIndex)
            .ToListAsync();

        job.Progress = 0.35;
        job.CurrentStep = "llm_extract";
        await _db.Updateable(job).ExecuteCommandAsync();

        var payload = await _graphExtract.ExtractAsync(template, chunks, doc.Title, ct);

        // 空抽取不覆盖旧子图，避免本体不匹配/LLM 偶发失败把历史节点清成 0
        if (payload.Entities.Count == 0)
        {
            var keepEntities = source.GraphEntityCount;
            var keepRelations = source.GraphRelationCount;
            job.Status = KnowledgeExtractJobStatus.Completed;
            job.Progress = 1;
            job.CurrentStep = "empty_kept_previous";
            job.EntityCount = 0;
            job.RelationCount = 0;
            job.ErrorMessage = keepEntities > 0
                ? $"本次抽取 0 实体（本体 {template.Code}），已保留上次 {keepEntities} 实体 / {keepRelations} 关系。请检查空间本体是否与文档领域匹配后重抽。"
                : $"本次抽取 0 实体（本体 {template.Code}）。文档领域与本体不匹配时几乎抽不出节点，请改用「通用知识」本体后重抽。";
            job.CompletedAt = DateTime.UtcNow;
            job.UpdatedAt = DateTime.UtcNow;
            await _db.Updateable(job).ExecuteCommandAsync();

            source.GraphExtractStatus = keepEntities > 0
                ? KnowledgeGraphExtractStatus.Ready
                : KnowledgeGraphExtractStatus.Failed;
            source.UpdatedAt = DateTime.UtcNow;
            await _db.Updateable(source).ExecuteCommandAsync();
            return;
        }

        // clear previous subgraph for source
        await _graphStore.DeleteBySourceAsync(job.UserId, job.SourceId, ct);
        await _db.Deleteable<KnowledgeRelationEdge>().Where(r => r.SourceId == job.SourceId).ExecuteCommandAsync();
        await _db.Deleteable<KnowledgeEntityNode>().Where(e => e.SourceId == job.SourceId).ExecuteCommandAsync();

        job.Progress = 0.65;
        job.CurrentStep = "persist";
        await _db.Updateable(job).ExecuteCommandAsync();

        var chunkByIndex = chunks.ToDictionary(c => c.ChunkIndex, c => c.Id);
        var entityRows = new List<KnowledgeEntityNode>();
        var nameToId = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);

        foreach (var e in payload.Entities)
        {
            var id = Guid.NewGuid();
            Guid? evidence = null;
            if (e.EvidenceChunkIndex is int idx && chunkByIndex.TryGetValue(idx, out var cid))
                evidence = cid;
            else if (chunks.Count > 0)
                evidence = chunks[0].Id;

            entityRows.Add(new KnowledgeEntityNode
            {
                Id = id,
                UserId = job.UserId,
                SpaceId = job.SpaceId,
                SourceId = job.SourceId,
                DocumentId = doc.Id,
                Type = e.Type,
                Name = e.Name,
                PropsJson = e.Props is { Count: > 0 } ? JsonSerializer.Serialize(e.Props) : null,
                EvidenceChunkId = evidence,
                GraphNodeId = id.ToString(),
                CreatedAt = DateTime.UtcNow
            });
            nameToId[$"{e.Type}|{e.Name}"] = id;
            nameToId[e.Name] = id;
        }

        if (entityRows.Count > 0)
            await _db.Insertable(entityRows).ExecuteCommandAsync();

        var relRows = new List<KnowledgeRelationEdge>();
        foreach (var r in payload.Relations)
        {
            if (!nameToId.TryGetValue(r.FromName, out var fromId) || !nameToId.TryGetValue(r.ToName, out var toId))
                continue;
            Guid? evidence = null;
            if (r.EvidenceChunkIndex is int idx && chunkByIndex.TryGetValue(idx, out var cid))
                evidence = cid;
            var rid = Guid.NewGuid();
            relRows.Add(new KnowledgeRelationEdge
            {
                Id = rid,
                UserId = job.UserId,
                SpaceId = job.SpaceId,
                SourceId = job.SourceId,
                Type = r.Type,
                FromEntityId = fromId,
                ToEntityId = toId,
                EvidenceChunkId = evidence,
                GraphEdgeId = rid.ToString(),
                CreatedAt = DateTime.UtcNow
            });
        }

        if (relRows.Count > 0)
            await _db.Insertable(relRows).ExecuteCommandAsync();

        job.Progress = 0.85;
        job.CurrentStep = "neo4j";
        await _db.Updateable(job).ExecuteCommandAsync();
        await _graphStore.UpsertSubgraphAsync(job.UserId, job.SpaceId, job.SourceId, entityRows, relRows, ct);

        job.Status = KnowledgeExtractJobStatus.Completed;
        job.Progress = 1;
        job.CurrentStep = "done";
        job.EntityCount = entityRows.Count;
        job.RelationCount = relRows.Count;
        job.CompletedAt = DateTime.UtcNow;
        job.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(job).ExecuteCommandAsync();

        source.GraphExtractStatus = KnowledgeGraphExtractStatus.Ready;
        source.GraphEntityCount = entityRows.Count;
        source.GraphRelationCount = relRows.Count;
        source.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(source).ExecuteCommandAsync();
    }

    private async Task<(IReadOnlyList<KnowledgeEntityItem> Entities, string Context, IReadOnlyList<Guid> EvidenceChunkIds)> BuildGraphContextAsync(
        Guid userId, Guid spaceId, string question, KnowledgeRefinedQuery? refined, CancellationToken ct)
    {
        if (!_options.Graph.Enabled)
            return ([], "", []);

        var all = await _db.Queryable<KnowledgeEntityNode>()
            .Where(e => e.UserId == userId && e.SpaceId == spaceId)
            .Take(800)
            .ToListAsync();
        if (all.Count == 0) return ([], "", []);

        var linkTerms = CollectGraphLinkTerms(question, refined);
        var matched = LinkGraphEntities(all, question, linkTerms);

        if (matched.Count == 0
            && (question.Contains("有哪些", StringComparison.Ordinal)
                || question.Contains("概述", StringComparison.Ordinal)
                || question.Contains("总结", StringComparison.Ordinal)))
        {
            matched = all.Take(8).ToList();
        }

        if (matched.Count == 0) return ([], "", []);

        var seedIds = matched.Select(m => m.Id).ToHashSet();
        var rels = await _db.Queryable<KnowledgeRelationEdge>()
            .Where(r => r.SpaceId == spaceId && (seedIds.Contains(r.FromEntityId) || seedIds.Contains(r.ToEntityId)))
            .Take(60)
            .ToListAsync();

        var neighborIds = rels
            .SelectMany(r => new[] { r.FromEntityId, r.ToEntityId })
            .Where(id => !seedIds.Contains(id))
            .Distinct()
            .ToList();
        var neighbors = neighborIds.Count == 0
            ? new List<KnowledgeEntityNode>()
            : await _db.Queryable<KnowledgeEntityNode>().Where(e => neighborIds.Contains(e.Id)).ToListAsync();

        var expanded = matched.Concat(neighbors).DistinctBy(e => e.Id).ToList();
        var byId = expanded.ToDictionary(e => e.Id);

        var evidenceIds = new List<Guid>();
        foreach (var e in expanded)
        {
            if (e.EvidenceChunkId is Guid cid)
                evidenceIds.Add(cid);
        }

        foreach (var r in rels)
        {
            if (r.EvidenceChunkId is Guid cid)
                evidenceIds.Add(cid);
        }

        var sb = new StringBuilder();
        sb.AppendLine("【知识图谱子图】（结论须能对应到参考片段 [n]；无证据写「片段未覆盖」）");
        foreach (var e in matched)
        {
            sb.AppendLine($"- 实体（{e.Type}）：{e.Name}");
            if (!string.IsNullOrWhiteSpace(e.PropsJson))
                sb.AppendLine($"  属性：{e.PropsJson}");
        }

        foreach (var r in rels)
        {
            if (!byId.TryGetValue(r.FromEntityId, out var from) || !byId.TryGetValue(r.ToEntityId, out var to))
                continue;
            sb.AppendLine($"- 关系：{from.Name} -[{r.Type}]-> {to.Name}");
        }

        var items = matched.Select(e => MapEntity(e, 0)).ToList();
        var distinctEvidence = evidenceIds.Distinct().Take(Math.Max(1, _options.Graph.AskEvidenceChunkLimit * 2)).ToList();
        return (items, sb.ToString(), distinctEvidence);
    }

    private static List<string> CollectGraphLinkTerms(string question, KnowledgeRefinedQuery? refined)
    {
        var terms = new List<string>();
        void Add(string? t)
        {
            t = t?.Trim();
            if (string.IsNullOrWhiteSpace(t) || t.Length < 2) return;
            if (!terms.Any(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase)))
                terms.Add(t);
        }

        if (refined is not null)
        {
            foreach (var e in refined.Entities) Add(e);
            foreach (var i in refined.Intents) Add(i);
            foreach (var s in refined.Synonyms) Add(s);
            Add(refined.Rewritten);
        }

        Add(question);
        return terms;
    }

    private static List<KnowledgeEntityNode> LinkGraphEntities(
        List<KnowledgeEntityNode> all,
        string question,
        IReadOnlyList<string> linkTerms)
    {
        var scored = new List<(KnowledgeEntityNode Entity, int Score)>();
        foreach (var e in all)
        {
            if (string.IsNullOrWhiteSpace(e.Name) || e.Name.Length < 2) continue;
            var score = 0;
            if (question.Contains(e.Name, StringComparison.OrdinalIgnoreCase))
                score += 30 + Math.Min(20, e.Name.Length);

            foreach (var term in linkTerms)
            {
                if (string.Equals(term, e.Name, StringComparison.OrdinalIgnoreCase))
                    score += 40;
                else if (term.Contains(e.Name, StringComparison.OrdinalIgnoreCase))
                    score += 18;
                else if (e.Name.Contains(term, StringComparison.OrdinalIgnoreCase) && term.Length >= 2)
                    score += 12;
            }

            if (score > 0)
                scored.Add((e, score));
        }

        return scored
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Entity.Name.Length)
            .Select(x => x.Entity)
            .DistinctBy(e => e.Id)
            .Take(12)
            .ToList();
    }

    /// <summary>把图谱证据 chunk 并入检索命中，便于 [n] 引用碎片块。</summary>
    private async Task<(List<RetrievedHit> Hits, int Added)> FuseGraphEvidenceChunksAsync(
        Guid userId,
        Guid spaceId,
        List<RetrievedHit> hits,
        IReadOnlyList<Guid> evidenceChunkIds,
        CancellationToken ct)
    {
        if (evidenceChunkIds.Count == 0) return (hits, 0);

        var existing = hits.Select(h => h.Chunk.Id).ToHashSet();
        var limit = Math.Clamp(_options.Graph.AskEvidenceChunkLimit, 1, 12);
        var missingIds = evidenceChunkIds
            .Where(id => !existing.Contains(id))
            .Distinct()
            .Take(limit)
            .ToList();
        if (missingIds.Count == 0) return (hits, 0);

        var chunks = await _db.Queryable<KnowledgeChunkEntity>()
            .Where(c => c.UserId == userId && c.SpaceId == spaceId && missingIds.Contains(c.Id))
            .Where(c => c.ChunkRole == null || c.ChunkRole == "child")
            .ToListAsync();
        if (chunks.Count == 0) return (hits, 0);

        var order = missingIds.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
        chunks = chunks.OrderBy(c => order.GetValueOrDefault(c.Id, 999)).ToList();

        var parentIds = chunks
            .Where(c => c.ParentChunkId is not null)
            .Select(c => c.ParentChunkId!.Value)
            .Distinct()
            .ToList();
        var parents = parentIds.Count == 0
            ? new Dictionary<Guid, KnowledgeChunkEntity>()
            : (await _db.Queryable<KnowledgeChunkEntity>().Where(c => parentIds.Contains(c.Id)).ToListAsync())
                .ToDictionary(c => c.Id);

        var baseScore = hits.Count > 0 ? hits.Min(h => h.Score) : 0.55;
        var fused = new List<RetrievedHit>(hits);
        var added = 0;
        foreach (var chunk in chunks)
        {
            var document = await _db.Queryable<KnowledgeDocumentEntity>().InSingleAsync(chunk.DocumentId);
            string? parentContent = null;
            if (chunk.ParentChunkId is Guid pid && parents.TryGetValue(pid, out var parent))
                parentContent = parent.Content;

            var isExampleImage = IsExampleImageChunk(chunk.Modality, chunk.AssetPath);
            var provenance = NormalizeExampleImageProvenance(chunk.ProvenanceLabel, isExampleImage)
                             ?? chunk.ProvenanceLabel;
            var score = Math.Max(0.05, Math.Round(baseScore - 0.03 - added * 0.01, 4));

            string contextContent;
            if (isExampleImage)
            {
                var parentClip = parentContent is null
                    ? null
                    : parentContent.Length > 500 ? parentContent[..500] + "…" : parentContent;
                contextContent =
                    $"【示例图片·图谱证据】{provenance ?? chunk.HeadingPath}\n【图注/描述】\n{chunk.Content}"
                    + (parentClip is null ? "" : $"\n【邻近正文】\n{parentClip}");
            }
            else if (parentContent is null)
            {
                contextContent = $"【图谱证据】{provenance ?? chunk.HeadingPath}\n{chunk.Content}";
            }
            else
            {
                var parentClip = parentContent.Length > 800 ? parentContent[..800] + "…" : parentContent;
                contextContent =
                    $"【图谱证据】{provenance ?? chunk.HeadingPath}\n【命中片段】\n{chunk.Content}\n【父块摘要】\n{parentClip}";
            }

            var mapped = MapChunkItem(chunk, score, parentContent);
            if (!string.IsNullOrWhiteSpace(provenance) && provenance != mapped.ProvenanceLabel)
                mapped = mapped with { ProvenanceLabel = provenance };

            fused.Add(new RetrievedHit(
                mapped,
                document?.Title ?? "文档",
                chunk.SourceId,
                score,
                contextContent));
            added++;
        }

        return (fused, added);
    }

    private async Task<KnowledgeOntologyEntity> EnsureOntologyAsync(
        Guid userId, KnowledgeSpaceEntity space, CancellationToken ct)
    {
        var existing = await _db.Queryable<KnowledgeOntologyEntity>()
            .Where(o => o.SpaceId == space.Id)
            .Take(1)
            .ToListAsync();
        if (existing.Count > 0) return existing[0];

        var template = KnowledgeOntologyDefaults.Resolve(
            space.OntologyCode ?? _options.Graph.DefaultOntology);
        var entity = new KnowledgeOntologyEntity
        {
            Id = Guid.NewGuid(),
            SpaceId = space.Id,
            UserId = userId,
            Code = template.Code,
            Name = template.Name,
            EntityTypesJson = KnowledgeOntologyDefaults.EntityTypesJson(template),
            RelationTypesJson = KnowledgeOntologyDefaults.RelationTypesJson(template),
            FieldHintsJson = KnowledgeOntologyDefaults.FieldHintsJson(template),
            CreatedAt = DateTime.UtcNow
        };
        await _db.Insertable(entity).ExecuteCommandAsync();
        if (string.IsNullOrWhiteSpace(space.OntologyCode))
        {
            space.OntologyCode = template.Code;
            space.UpdatedAt = DateTime.UtcNow;
            await _db.Updateable(space).ExecuteCommandAsync();
        }

        return entity;
    }

    private static KnowledgeEntityItem MapEntity(KnowledgeEntityNode e, int relationCount)
    {
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(e.PropsJson))
        {
            try
            {
                var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(e.PropsJson);
                if (dict is not null)
                {
                    foreach (var kv in dict)
                        props[kv.Key] = kv.Value;
                }
            }
            catch { /* ignore */ }
        }

        return new KnowledgeEntityItem(e.Id, e.SourceId, e.Type, e.Name, props, e.EvidenceChunkId, relationCount);
    }

    private static KnowledgeExtractJobSummary MapExtractJob(KnowledgeExtractJobEntity job) =>
        new(job.Id, job.SourceId, job.Status, ExtractStatusLabel(job.Status), job.Progress, job.CurrentStep,
            job.EntityCount, job.RelationCount, job.ErrorMessage, job.CreatedAt, job.CompletedAt);

    private static string ExtractStatusLabel(int status) => status switch
    {
        KnowledgeExtractJobStatus.Pending => "Pending",
        KnowledgeExtractJobStatus.Running => "Running",
        KnowledgeExtractJobStatus.Completed => "Completed",
        KnowledgeExtractJobStatus.Failed => "Failed",
        _ => "Unknown"
    };

    private static string GraphExtractStatusLabel(int status) => status switch
    {
        KnowledgeGraphExtractStatus.None => "None",
        KnowledgeGraphExtractStatus.Pending => "Pending",
        KnowledgeGraphExtractStatus.Running => "Running",
        KnowledgeGraphExtractStatus.Ready => "Ready",
        KnowledgeGraphExtractStatus.Failed => "Failed",
        _ => "Unknown"
    };

    private static List<string> DeserializeStringList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<string>>(json) ?? []; }
        catch { return []; }
    }
}
