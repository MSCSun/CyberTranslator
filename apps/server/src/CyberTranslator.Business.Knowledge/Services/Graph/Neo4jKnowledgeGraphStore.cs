using CyberTranslator.Business.Knowledge.Abstractions;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Infrastructure.Entities;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;

namespace CyberTranslator.Business.Knowledge.Services.Graph;

/// <summary>可选 Neo4j HTTP 同步；失败只记日志，SQL 仍是权威。</summary>
public sealed class Neo4jKnowledgeGraphStore : IKnowledgeGraphStore
{
    private readonly HttpClient _http;
    private readonly KnowledgeGraphOptions _options;
    private readonly ILogger<Neo4jKnowledgeGraphStore> _logger;

    public Neo4jKnowledgeGraphStore(
        IHttpClientFactory httpClientFactory,
        IOptions<KnowledgeOptions> options,
        ILogger<Neo4jKnowledgeGraphStore> logger)
    {
        _options = options.Value.Graph;
        _logger = logger;
        _http = httpClientFactory.CreateClient(nameof(Neo4jKnowledgeGraphStore));
        _http.Timeout = TimeSpan.FromSeconds(20);
        var baseUri = (_options.HttpUri ?? "http://localhost:7474").TrimEnd('/') + "/";
        _http.BaseAddress = new Uri(baseUri);
        var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.Username}:{_options.Password}"));
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", token);
    }

    private bool IsNeo4jProvider
        => _options.Enabled
           && string.Equals(_options.Provider, "Neo4j", StringComparison.OrdinalIgnoreCase);

    public async Task<(bool Reachable, string? Error)> PingAsync(CancellationToken ct = default)
    {
        if (!_options.Enabled)
            return (false, "图谱功能已关闭");
        if (!string.Equals(_options.Provider, "Neo4j", StringComparison.OrdinalIgnoreCase))
            return (false, $"当前 Provider={_options.Provider}，未启用 Neo4j");

        try
        {
            var body = new
            {
                statements = new object[]
                {
                    new
                    {
                        statement = "RETURN 1 AS ok",
                        parameters = new { }
                    }
                }
            };
            using var response = await _http.PostAsJsonAsync("db/neo4j/tx/commit", body, ct);
            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync(ct);
                return (false, $"{(int)response.StatusCode} {Truncate(err, 200)}");
            }

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task UpsertSubgraphAsync(
        Guid userId,
        Guid spaceId,
        Guid sourceId,
        IReadOnlyList<KnowledgeEntityNode> entities,
        IReadOnlyList<KnowledgeRelationEdge> relations,
        CancellationToken ct)
    {
        if (!IsNeo4jProvider) return;

        try
        {
            await DeleteBySourceAsync(userId, sourceId, ct);
            await WriteStatementsAsync(BuildUpsertStatements(userId, spaceId, sourceId, entities, relations), ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Neo4j unavailable; graph kept in SQL only.");
        }
    }

    public async Task SyncSpaceAsync(
        Guid userId,
        Guid spaceId,
        IReadOnlyList<KnowledgeEntityNode> entities,
        IReadOnlyList<KnowledgeRelationEdge> relations,
        CancellationToken ct)
    {
        if (!IsNeo4jProvider)
            throw new InvalidOperationException("当前未启用 Neo4j Provider。");

        await DeleteBySpaceAsync(userId, spaceId, ct);

        var bySource = entities.GroupBy(e => e.SourceId);
        var relBySource = relations.ToLookup(r => r.SourceId);
        foreach (var group in bySource)
        {
            var sourceEntities = group.ToList();
            var sourceRels = relBySource[group.Key].ToList();
            await WriteStatementsAsync(
                BuildUpsertStatements(userId, spaceId, group.Key, sourceEntities, sourceRels),
                ct);
        }
    }

    public async Task DeleteBySourceAsync(Guid userId, Guid sourceId, CancellationToken ct)
    {
        if (!IsNeo4jProvider) return;

        try
        {
            await WriteStatementsAsync(
            [
                new
                {
                    statement = """
                        MATCH (n:KnowledgeEntity {user_id: $userId, source_id: $sourceId})
                        DETACH DELETE n
                        """,
                    parameters = new { userId = userId.ToString(), sourceId = sourceId.ToString() }
                }
            ], ct);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Neo4j delete failed (optional)");
        }
    }

    private async Task DeleteBySpaceAsync(Guid userId, Guid spaceId, CancellationToken ct)
    {
        await WriteStatementsAsync(
        [
            new
            {
                statement = """
                    MATCH (n:KnowledgeEntity {user_id: $userId, space_id: $spaceId})
                    DETACH DELETE n
                    """,
                parameters = new { userId = userId.ToString(), spaceId = spaceId.ToString() }
            }
        ], ct);
    }

    private static List<object> BuildUpsertStatements(
        Guid userId,
        Guid spaceId,
        Guid sourceId,
        IReadOnlyList<KnowledgeEntityNode> entities,
        IReadOnlyList<KnowledgeRelationEdge> relations)
    {
        var statements = new List<object>();
        foreach (var e in entities)
        {
            statements.Add(new
            {
                statement = """
                    MERGE (n:KnowledgeEntity {id: $id})
                    SET n.user_id = $userId, n.space_id = $spaceId, n.source_id = $sourceId,
                        n.type = $type, n.name = $name, n.props = $props
                    """,
                parameters = new
                {
                    id = e.Id.ToString(),
                    userId = userId.ToString(),
                    spaceId = spaceId.ToString(),
                    sourceId = sourceId.ToString(),
                    type = e.Type,
                    name = e.Name,
                    props = e.PropsJson ?? "{}"
                }
            });
        }

        var byId = entities.ToDictionary(x => x.Id);
        foreach (var r in relations)
        {
            if (!byId.ContainsKey(r.FromEntityId) || !byId.ContainsKey(r.ToEntityId)) continue;
            statements.Add(new
            {
                statement = """
                    MATCH (a:KnowledgeEntity {id: $fromId}), (b:KnowledgeEntity {id: $toId})
                    MERGE (a)-[rel:KNOWS_REL {id: $id}]->(b)
                    SET rel.type = $type, rel.user_id = $userId, rel.space_id = $spaceId, rel.source_id = $sourceId
                    """,
                parameters = new
                {
                    id = r.Id.ToString(),
                    fromId = r.FromEntityId.ToString(),
                    toId = r.ToEntityId.ToString(),
                    type = r.Type,
                    userId = userId.ToString(),
                    spaceId = spaceId.ToString(),
                    sourceId = sourceId.ToString()
                }
            });
        }

        return statements;
    }

    private async Task WriteStatementsAsync(IReadOnlyList<object> statements, CancellationToken ct)
    {
        if (statements.Count == 0) return;

        for (var i = 0; i < statements.Count; i += 40)
        {
            var batch = statements.Skip(i).Take(40).ToList();
            var body = new { statements = batch };
            using var response = await _http.PostAsJsonAsync("db/neo4j/tx/commit", body, ct);
            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync(ct);
                throw new InvalidOperationException($"Neo4j write failed: {(int)response.StatusCode} {Truncate(err, 300)}");
            }
        }
    }

    private static string Truncate(string value, int max)
        => value.Length <= max ? value : value[..max] + "…";
}
