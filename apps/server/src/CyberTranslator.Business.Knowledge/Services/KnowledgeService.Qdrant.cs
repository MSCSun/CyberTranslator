using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Business.Knowledge.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Business.Knowledge.Models;
using SqlSugar;

namespace CyberTranslator.Business.Knowledge.Services;

public sealed partial class KnowledgeService
{
    public async Task<KnowledgeQdrantStatusItem> GetQdrantStatusAsync(CancellationToken ct)
    {
        var s = await _vectors.GetStatusAsync(ct);
        return new KnowledgeQdrantStatusItem(
            s.Enabled, s.Reachable, s.BaseUrl, s.Collection, s.CollectionExists, s.PointsCount, s.Error);
    }

    public async Task<KnowledgeQdrantSpaceSummary> GetQdrantSpaceSummaryAsync(
        Guid userId, Guid spaceId, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        var qdrant = await GetQdrantStatusAsync(ct);

        var sources = await _db.Queryable<KnowledgeSourceEntity>()
            .Where(s => s.UserId == userId && s.SpaceId == spaceId)
            .OrderBy(s => s.CreatedAt, OrderByType.Desc)
            .ToListAsync();

        var chunkRows = await _db.Queryable<KnowledgeChunkEntity>()
            .Where(c => c.UserId == userId && c.SpaceId == spaceId)
            .Select(c => new { c.SourceId, c.VectorId })
            .ToListAsync();
        var bySource = chunkRows
            .GroupBy(c => c.SourceId)
            .ToDictionary(
                g => g.Key,
                g => (ChunkCount: g.Count(), VectorizedCount: g.Count(x => !string.IsNullOrWhiteSpace(x.VectorId))));

        var rows = new List<KnowledgeQdrantSourceSummary>();
        var totalChunks = 0;
        var totalVectorized = 0;
        foreach (var s in sources)
        {
            bySource.TryGetValue(s.Id, out var st);
            var chunkCount = st.ChunkCount;
            var vectorized = st.VectorizedCount;
            totalChunks += chunkCount;
            totalVectorized += vectorized;
            rows.Add(new KnowledgeQdrantSourceSummary(
                s.Id,
                s.Title,
                chunkCount,
                vectorized,
                s.Status,
                StatusLabel(s.Status)));
        }

        return new KnowledgeQdrantSpaceSummary(
            spaceId,
            sources.Count,
            totalChunks,
            totalVectorized,
            rows,
            qdrant);
    }

    public async Task<IReadOnlyList<KnowledgeQdrantPointItem>> ListQdrantPointsAsync(
        Guid userId, Guid spaceId, Guid? sourceId, int? limit, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        var points = await _vectors.ScrollPointsAsync(userId, spaceId, sourceId, limit ?? 20, ct);
        return points
            .Select(p => new KnowledgeQdrantPointItem(
                p.ChunkId, p.DocumentId, p.SourceId, p.Title, p.Category, p.Tags))
            .ToList();
    }

    public async Task<IReadOnlyList<KnowledgeQdrantSearchHit>> DebugQdrantSearchAsync(
        Guid userId, Guid spaceId, KnowledgeQdrantSearchRequest request, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        var query = (request.Query ?? "").Trim();
        if (string.IsNullOrWhiteSpace(query))
            throw new InvalidOperationException("检索词不能为空。");

        var status = await _vectors.GetStatusAsync(ct);
        if (!status.Reachable)
            return [];

        try
        {
            var vector = await _embedding.EmbedAsync(query, ct);
            var hits = await _vectors.SearchAsync(
                userId,
                spaceId,
                vector,
                Math.Clamp(request.TopK ?? _options.SearchTopK, 1, 30),
                scoreThreshold: 0, // debug: show wider band
                category: null,
                tags: null,
                ct);
            return hits
                .Select(h => new KnowledgeQdrantSearchHit(
                    h.ChunkId, h.DocumentId, h.SourceId, h.Title, h.Category, h.Tags, h.Score))
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Debug Qdrant search failed");
            return [];
        }
    }
}
