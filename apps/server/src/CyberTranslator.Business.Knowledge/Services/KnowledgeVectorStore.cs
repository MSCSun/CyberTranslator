using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Abstractions;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Business.Knowledge.Services;

public sealed class KnowledgeVectorStore : IKnowledgeVectorStore
{
    private readonly HttpClient _http;
    private readonly QdrantOptions _qdrant;
    private readonly KnowledgeOptions _knowledge;
    private readonly ILogger<KnowledgeVectorStore> _logger;

    public KnowledgeVectorStore(
        IHttpClientFactory httpClientFactory,
        IOptions<QdrantOptions> qdrant,
        IOptions<KnowledgeOptions> knowledge,
        ILogger<KnowledgeVectorStore> logger)
    {
        _http = httpClientFactory.CreateClient();
        _qdrant = qdrant.Value;
        _knowledge = knowledge.Value;
        _logger = logger;
        _http.BaseAddress = new Uri(_qdrant.BaseUrl.TrimEnd('/') + "/");
        _http.Timeout = TimeSpan.FromSeconds(30);
    }

    private string Collection =>
        string.IsNullOrWhiteSpace(_knowledge.QdrantCollection)
            ? "knowledge_chunks"
            : _knowledge.QdrantCollection;

    private string MultimodalCollection =>
        string.IsNullOrWhiteSpace(_knowledge.QdrantMultimodalCollection)
            ? "knowledge_multimodal"
            : _knowledge.QdrantMultimodalCollection;

    public Task EnsureCollectionAsync(CancellationToken ct) =>
        EnsureCollectionInternalAsync(Collection, _qdrant.VectorSize, ct);

    public Task EnsureMultimodalCollectionAsync(int vectorSize, CancellationToken ct) =>
        EnsureCollectionInternalAsync(MultimodalCollection, vectorSize, ct);

    private async Task EnsureCollectionInternalAsync(string collection, int vectorSize, CancellationToken ct)
    {
        if (!_qdrant.Enabled) return;

        try
        {
            var exists = await _http.GetAsync($"collections/{collection}", ct);
            if (exists.IsSuccessStatusCode) return;
            if (exists.StatusCode != HttpStatusCode.NotFound)
                exists.EnsureSuccessStatusCode();

            var payload = new
            {
                vectors = new { size = vectorSize, distance = _qdrant.Distance }
            };
            var create = await _http.PutAsJsonAsync($"collections/{collection}", payload, ct);
            create.EnsureSuccessStatusCode();
            _logger.LogInformation("Qdrant collection {Collection} created for knowledge.", collection);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to ensure knowledge Qdrant collection {Collection}", collection);
        }
    }

    public Task<bool> TryUpsertChunkAsync(
        Guid userId,
        Guid spaceId,
        Guid sourceId,
        Guid documentId,
        Guid chunkId,
        string title,
        string? category,
        IReadOnlyList<string> tags,
        float[] vector,
        CancellationToken ct,
        KnowledgeVectorPayload? payload = null) =>
        UpsertInternalAsync(Collection, _qdrant.VectorSize, userId, spaceId, sourceId, documentId, chunkId,
            title, category, tags, vector, ct, payload);

    public Task<bool> TryUpsertMultimodalChunkAsync(
        Guid userId,
        Guid spaceId,
        Guid sourceId,
        Guid documentId,
        Guid chunkId,
        string title,
        string? category,
        IReadOnlyList<string> tags,
        float[] vector,
        int vectorSize,
        CancellationToken ct,
        KnowledgeVectorPayload? payload = null) =>
        UpsertInternalAsync(MultimodalCollection, vectorSize, userId, spaceId, sourceId, documentId, chunkId,
            title, category, tags, vector, ct, payload);

    private async Task<bool> UpsertInternalAsync(
        string collection,
        int expectedSize,
        Guid userId,
        Guid spaceId,
        Guid sourceId,
        Guid documentId,
        Guid chunkId,
        string title,
        string? category,
        IReadOnlyList<string> tags,
        float[] vector,
        CancellationToken ct,
        KnowledgeVectorPayload? extra)
    {
        if (!_qdrant.Enabled || vector.Length != expectedSize) return false;

        try
        {
            var body = new
            {
                points = new[]
                {
                    new
                    {
                        id = chunkId.ToString(),
                        vector,
                        payload = new
                        {
                            user_id = userId.ToString(),
                            space_id = spaceId.ToString(),
                            source_id = sourceId.ToString(),
                            document_id = documentId.ToString(),
                            chunk_id = chunkId.ToString(),
                            title,
                            category = category ?? "",
                            tags = tags.ToArray(),
                            parent_chunk_id = extra?.ParentChunkId?.ToString() ?? "",
                            modality = extra?.Modality ?? "",
                            lane = extra?.Lane ?? "",
                            heading_path = extra?.HeadingPath ?? "",
                            page = extra?.Page ?? 0,
                            start_ms = extra?.StartMs ?? -1,
                            end_ms = extra?.EndMs ?? -1,
                            provenance_label = extra?.ProvenanceLabel ?? "",
                            chunk_role = extra?.ChunkRole ?? ""
                        }
                    }
                }
            };

            var response = await _http.PutAsJsonAsync($"collections/{collection}/points?wait=true", body, ct);
            response.EnsureSuccessStatusCode();
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            _logger.LogWarning(
                ex,
                "Qdrant unreachable at {BaseUrl}; chunk {ChunkId} kept as SQL-only. Start Docker qdrant then reindex.",
                _qdrant.BaseUrl,
                chunkId);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Qdrant upsert failed for chunk {ChunkId}", chunkId);
            return false;
        }
    }

    public async Task DeleteBySourceAsync(Guid userId, Guid sourceId, CancellationToken ct)
    {
        if (!_qdrant.Enabled) return;
        var filter = new object[]
        {
            MatchKeyword("user_id", userId.ToString()),
            MatchKeyword("source_id", sourceId.ToString())
        };
        await FilterDeleteAsync(Collection, filter, ct);
        await FilterDeleteAsync(MultimodalCollection, filter, ct);
    }

    public async Task DeleteBySpaceAsync(Guid userId, Guid spaceId, CancellationToken ct)
    {
        if (!_qdrant.Enabled) return;
        var filter = new object[]
        {
            MatchKeyword("user_id", userId.ToString()),
            MatchKeyword("space_id", spaceId.ToString())
        };
        await FilterDeleteAsync(Collection, filter, ct);
        await FilterDeleteAsync(MultimodalCollection, filter, ct);
    }

    public Task<IReadOnlyList<KnowledgeVectorHit>> SearchAsync(
        Guid userId,
        Guid spaceId,
        float[] vector,
        int topK,
        double? scoreThreshold,
        string? category,
        IReadOnlyList<string>? tags,
        CancellationToken ct) =>
        SearchInternalAsync(Collection, _qdrant.VectorSize, userId, spaceId, vector, topK, scoreThreshold, category, tags, ct);

    public Task<IReadOnlyList<KnowledgeVectorHit>> SearchMultimodalAsync(
        Guid userId,
        Guid spaceId,
        float[] vector,
        int vectorSize,
        int topK,
        double? scoreThreshold,
        CancellationToken ct,
        string? category = null,
        IReadOnlyList<string>? tags = null) =>
        SearchInternalAsync(MultimodalCollection, vectorSize, userId, spaceId, vector, topK, scoreThreshold, category, tags, ct);

    private async Task<IReadOnlyList<KnowledgeVectorHit>> SearchInternalAsync(
        string collection,
        int expectedSize,
        Guid userId,
        Guid spaceId,
        float[] vector,
        int topK,
        double? scoreThreshold,
        string? category,
        IReadOnlyList<string>? tags,
        CancellationToken ct)
    {
        if (!_qdrant.Enabled || vector.Length != expectedSize)
            return [];

        try
        {
            var must = new List<object>
            {
                MatchKeyword("user_id", userId.ToString()),
                MatchKeyword("space_id", spaceId.ToString())
            };
            if (!string.IsNullOrWhiteSpace(category))
                must.Add(MatchKeyword("category", category));
            if (tags is { Count: > 0 })
            {
                foreach (var tag in tags.Where(t => !string.IsNullOrWhiteSpace(t)))
                    must.Add(new { key = "tags", match = new { any = new[] { tag } } });
            }

            var request = new
            {
                vector,
                limit = Math.Clamp(topK, 1, 30),
                with_payload = true,
                score_threshold = scoreThreshold ?? _knowledge.ScoreThreshold,
                filter = new { must }
            };

            var response = await _http.PostAsJsonAsync($"collections/{collection}/points/search", request, ct);
            if (response.StatusCode == HttpStatusCode.NotFound) return [];
            response.EnsureSuccessStatusCode();

            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if (!doc.RootElement.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Array)
                return [];

            var hits = new List<KnowledgeVectorHit>();
            foreach (var item in result.EnumerateArray())
            {
                if (!item.TryGetProperty("payload", out var payload)) continue;
                if (!Guid.TryParse(GetString(payload, "chunk_id"), out var chunkId)) continue;
                Guid.TryParse(GetString(payload, "document_id"), out var documentId);
                Guid.TryParse(GetString(payload, "source_id"), out var sourceId);
                Guid.TryParse(GetString(payload, "space_id"), out var sid);
                var score = item.TryGetProperty("score", out var s) ? s.GetDouble() : 0;
                var tagList = new List<string>();
                if (payload.TryGetProperty("tags", out var tagsEl) && tagsEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var t in tagsEl.EnumerateArray())
                    {
                        var v = t.GetString();
                        if (!string.IsNullOrWhiteSpace(v)) tagList.Add(v);
                    }
                }

                hits.Add(new KnowledgeVectorHit(
                    chunkId, documentId, sourceId, sid,
                    GetString(payload, "title"),
                    NullIfEmpty(GetString(payload, "category")),
                    tagList,
                    Math.Round(score, 4),
                    NullIfEmpty(GetString(payload, "lane")),
                    NullIfEmpty(GetString(payload, "provenance_label"))));
            }

            return hits;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            _logger.LogWarning(ex, "Qdrant search unavailable at {BaseUrl}; falling back to SQL keyword search.", _qdrant.BaseUrl);
            return [];
        }
    }

    public async Task<KnowledgeQdrantCollectionStatus> GetStatusAsync(CancellationToken ct)
    {
        if (!_qdrant.Enabled)
        {
            return new KnowledgeQdrantCollectionStatus(
                false, false, _qdrant.BaseUrl, Collection, false, null, "Qdrant:Enabled=false");
        }

        try
        {
            using var response = await _http.GetAsync($"collections/{Collection}", ct);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new KnowledgeQdrantCollectionStatus(
                    true, true, _qdrant.BaseUrl, Collection, false, 0, null);
            }

            response.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            long? points = null;
            if (doc.RootElement.TryGetProperty("result", out var result))
            {
                if (result.TryGetProperty("points_count", out var pc))
                    points = pc.GetInt64();
                else if (result.TryGetProperty("indexed_vectors_count", out var iv))
                    points = iv.GetInt64();
            }

            return new KnowledgeQdrantCollectionStatus(
                true, true, _qdrant.BaseUrl, Collection, true, points, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            return new KnowledgeQdrantCollectionStatus(
                true, false, _qdrant.BaseUrl, Collection, false, null, ex.Message);
        }
        catch (Exception ex)
        {
            return new KnowledgeQdrantCollectionStatus(
                true, false, _qdrant.BaseUrl, Collection, false, null, ex.Message);
        }
    }

    public async Task<IReadOnlyList<KnowledgeQdrantPointPreview>> ScrollPointsAsync(
        Guid userId,
        Guid spaceId,
        Guid? sourceId,
        int limit,
        CancellationToken ct)
    {
        if (!_qdrant.Enabled) return [];

        try
        {
            var must = new List<object>
            {
                MatchKeyword("user_id", userId.ToString()),
                MatchKeyword("space_id", spaceId.ToString())
            };
            if (sourceId is Guid sid)
                must.Add(MatchKeyword("source_id", sid.ToString()));

            var body = new
            {
                limit = Math.Clamp(limit, 1, 50),
                with_payload = true,
                with_vector = false,
                filter = new { must }
            };

            using var response = await _http.PostAsJsonAsync($"collections/{Collection}/points/scroll", body, ct);
            if (response.StatusCode == HttpStatusCode.NotFound) return [];
            response.EnsureSuccessStatusCode();

            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if (!doc.RootElement.TryGetProperty("result", out var result)) return [];
            if (!result.TryGetProperty("points", out var points) || points.ValueKind != JsonValueKind.Array)
                return [];

            var list = new List<KnowledgeQdrantPointPreview>();
            foreach (var item in points.EnumerateArray())
            {
                if (!item.TryGetProperty("payload", out var payload)) continue;
                if (!Guid.TryParse(GetString(payload, "chunk_id"), out var chunkId)) continue;
                Guid.TryParse(GetString(payload, "document_id"), out var documentId);
                Guid.TryParse(GetString(payload, "source_id"), out var sourceGuid);
                var tagList = new List<string>();
                if (payload.TryGetProperty("tags", out var tagsEl) && tagsEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var t in tagsEl.EnumerateArray())
                    {
                        var v = t.GetString();
                        if (!string.IsNullOrWhiteSpace(v)) tagList.Add(v);
                    }
                }

                list.Add(new KnowledgeQdrantPointPreview(
                    chunkId,
                    documentId,
                    sourceGuid,
                    GetString(payload, "title"),
                    NullIfEmpty(GetString(payload, "category")),
                    tagList));
            }

            return list;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            _logger.LogWarning(ex, "Qdrant scroll unavailable at {BaseUrl}", _qdrant.BaseUrl);
            return [];
        }
    }

    private async Task FilterDeleteAsync(string collection, object[] must, CancellationToken ct)
    {
        try
        {
            var body = new { filter = new { must } };
            var response = await _http.PostAsJsonAsync($"collections/{collection}/points/delete?wait=true", body, ct);
            if (response.StatusCode == HttpStatusCode.NotFound) return;
            response.EnsureSuccessStatusCode();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Qdrant filter delete failed for knowledge collection {Collection}", collection);
        }
    }

    private static object MatchKeyword(string key, string value) =>
        new { key, match = new { value } };

    private static string GetString(JsonElement payload, string name) =>
        payload.TryGetProperty(name, out var el) ? el.GetString() ?? "" : "";

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
