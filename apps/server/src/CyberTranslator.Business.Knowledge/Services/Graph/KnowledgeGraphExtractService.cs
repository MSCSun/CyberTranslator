using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Abstractions;
using System.Text;
using System.Text.Json;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;
using SqlSugar;

namespace CyberTranslator.Business.Knowledge.Services.Graph;

public sealed class KnowledgeGraphExtractService : IKnowledgeGraphExtractService
{
    private readonly ILLMClient _ollama;
    private readonly KnowledgeOptions _options;
    private readonly ILogger<KnowledgeGraphExtractService> _logger;

    public KnowledgeGraphExtractService(
        ILLMClient ollama,
        IOptions<KnowledgeOptions> options,
        ILogger<KnowledgeGraphExtractService> logger)
    {
        _ollama = ollama;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<GraphExtractPayload> ExtractAsync(
        OntologyTemplate ontology,
        IReadOnlyList<KnowledgeChunkEntity> chunks,
        string documentTitle,
        CancellationToken ct)
    {
        if (chunks.Count == 0)
            return new GraphExtractPayload([], []);

        var ordered = chunks.OrderBy(x => x.ChunkIndex).ToList();
        var windows = BuildWindows(ordered);
        var mergedEntities = new List<GraphExtractEntity>();
        var mergedRelations = new List<GraphExtractRelation>();

        for (var i = 0; i < windows.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var window = windows[i];
            var payload = await ExtractWindowAsync(ontology, window, documentTitle, i + 1, windows.Count, ct);
            mergedEntities.AddRange(payload.Entities);
            mergedRelations.AddRange(payload.Relations);
        }

        return MergePayloads(mergedEntities, mergedRelations, ontology);
    }

    private List<List<KnowledgeChunkEntity>> BuildWindows(List<KnowledgeChunkEntity> ordered)
    {
        var windowChars = Math.Max(2000, _options.Graph.ExtractWindowChars > 0
            ? _options.Graph.ExtractWindowChars
            : _options.Graph.MaxExtractChars);
        var overlap = Math.Clamp(_options.Graph.ExtractWindowOverlapChars, 0, windowChars / 2);
        var maxWindows = Math.Clamp(_options.Graph.ExtractMaxWindows, 1, 20);

        var windows = new List<List<KnowledgeChunkEntity>>();
        var start = 0;
        while (start < ordered.Count && windows.Count < maxWindows)
        {
            var bag = new List<KnowledgeChunkEntity>();
            var len = 0;
            for (var i = start; i < ordered.Count; i++)
            {
                var blockLen = ordered[i].Content?.Length ?? 0;
                if (bag.Count > 0 && len + blockLen > windowChars)
                    break;
                bag.Add(ordered[i]);
                len += blockLen + 24;
            }

            if (bag.Count == 0) break;
            windows.Add(bag);

            if (start + bag.Count >= ordered.Count) break;

            // 下一窗起点：尽量保留 overlap 字符对应的 chunk
            var keep = 0;
            var keepLen = 0;
            for (var i = bag.Count - 1; i >= 0; i--)
            {
                keepLen += bag[i].Content?.Length ?? 0;
                keep++;
                if (keepLen >= overlap) break;
            }

            var nextStart = start + bag.Count - keep;
            start = nextStart <= start ? start + bag.Count : nextStart;
        }

        return windows;
    }

    private async Task<GraphExtractPayload> ExtractWindowAsync(
        OntologyTemplate ontology,
        List<KnowledgeChunkEntity> windowChunks,
        string documentTitle,
        int windowIndex,
        int windowTotal,
        CancellationToken ct)
    {
        var sb = new StringBuilder();
        foreach (var c in windowChunks)
            sb.AppendLine($"[chunk:{c.ChunkIndex}]\n{c.Content}\n");

        var entityTypes = string.Join("、", ontology.EntityTypes);
        var relationTypes = string.Join("、", ontology.RelationTypes);
        var fields = string.Join("、", ontology.FieldHints);

        var prompt = $$"""
你是{{ontology.Name}}领域知识抽取助手。仅依据给定文本片段抽取实体与关系，输出严格 JSON（不要 markdown）：
{"entities":[{"type":"实体类型","name":"名称","props":{"字段":"值"},"evidenceChunkIndex":0}],"relations":[{"type":"关系类型","fromName":"起点实体名","toName":"终点实体名","evidenceChunkIndex":0}]}

约束：
1. type 必须来自实体类型列表：{{entityTypes}}（无法精确归类时用最接近类型，通用场景优先用「概念」）
2. 关系 type 必须来自：{{relationTypes}}
3. 可关注字段：{{fields}}
4. 不要编造文中未出现的专有名词；但对本段明确出现的系统、组件、技术、步骤、组织、产品等应尽量抽取
5. 本段目标约 5～20 个实体，并尽量给出实体间关系；文本极短时可少于 5
6. evidenceChunkIndex 必须是单个整数（不要用数组），取值来自文本中的 chunk 编号
7. 当前为长文档滑窗第 {{windowIndex}}/{{windowTotal}} 段，只抽取本段可见内容
8. fromName/toName 必须与 entities 中的 name 一致

文档标题：{{documentTitle}}

文本：
{{sb}}
""";

        try
        {
            var model = string.IsNullOrWhiteSpace(_options.Graph.ExtractModel)
                ? _options.ExtractModel
                : _options.Graph.ExtractModel;
            var raw = await _ollama.SendAsync(
                prompt,
                jsonMode: true,
                ct,
                model: model,
                temperature: 0.1,
                maxTokens: 2500);

            return ParsePayload(raw, ontology);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Graph extract LLM failed for {Title} window {W}/{T}",
                documentTitle, windowIndex, windowTotal);
            return new GraphExtractPayload([], []);
        }
    }

    private static GraphExtractPayload MergePayloads(
        List<GraphExtractEntity> entities,
        List<GraphExtractRelation> relations,
        OntologyTemplate ontology)
    {
        entities = entities
            .Select(e =>
            {
                var nt = KnowledgeOntologyDefaults.NormalizeEntityType(e.Type, ontology);
                return nt is null ? null : e with { Type = nt };
            })
            .Where(e => e is not null)
            .Select(e => e!)
            .GroupBy(e => $"{e.Type}|{e.Name}", StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var first = g.First();
                Dictionary<string, string>? props = null;
                foreach (var e in g)
                {
                    if (e.Props is not { Count: > 0 }) continue;
                    props ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var kv in e.Props)
                        props.TryAdd(kv.Key, kv.Value);
                }

                var evidence = g.Select(x => x.EvidenceChunkIndex).FirstOrDefault(x => x is not null);
                return first with { Props = props, EvidenceChunkIndex = evidence ?? first.EvidenceChunkIndex };
            })
            .Take(120)
            .ToList();

        var nameSet = entities.Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        relations = relations
            .Select(r =>
            {
                var nt = KnowledgeOntologyDefaults.NormalizeRelationType(r.Type, ontology);
                return nt is null ? null : r with { Type = nt };
            })
            .Where(r => r is not null)
            .Select(r => r!)
            .Where(r => nameSet.Contains(r.FromName) && nameSet.Contains(r.ToName))
            .GroupBy(r => $"{r.Type}|{r.FromName}|{r.ToName}", StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var first = g.First();
                var evidence = g.Select(x => x.EvidenceChunkIndex).FirstOrDefault(x => x is not null);
                return first with { EvidenceChunkIndex = evidence ?? first.EvidenceChunkIndex };
            })
            .Take(180)
            .ToList();

        return new GraphExtractPayload(entities, relations);
    }

    private static GraphExtractPayload ParsePayload(string raw, OntologyTemplate ontology)
    {
        var json = ExtractJson(raw);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var entities = new List<GraphExtractEntity>();
        if (root.TryGetProperty("entities", out var ents) && ents.ValueKind == JsonValueKind.Array)
        {
            foreach (var e in ents.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Object) continue;
                var type = ReadFlexibleString(e, "type");
                var name = ReadFlexibleString(e, "name");
                if (string.IsNullOrWhiteSpace(name)) continue;
                var normalized = KnowledgeOntologyDefaults.NormalizeEntityType(type, ontology);
                if (normalized is null) continue;
                Dictionary<string, string>? props = null;
                if (e.TryGetProperty("props", out var p) && p.ValueKind == JsonValueKind.Object)
                {
                    props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var prop in p.EnumerateObject())
                    {
                        var v = ReadJsonScalarAsString(prop.Value);
                        if (!string.IsNullOrWhiteSpace(v))
                            props[prop.Name] = v!;
                    }
                }

                var chunkIdx = ReadFlexibleInt32(e, "evidenceChunkIndex");
                entities.Add(new GraphExtractEntity(normalized, name!, props, chunkIdx));
            }
        }

        var relations = new List<GraphExtractRelation>();
        if (root.TryGetProperty("relations", out var rels) && rels.ValueKind == JsonValueKind.Array)
        {
            foreach (var r in rels.EnumerateArray())
            {
                if (r.ValueKind != JsonValueKind.Object) continue;
                var type = ReadFlexibleString(r, "type");
                var from = ReadFlexibleString(r, "fromName");
                var to = ReadFlexibleString(r, "toName");
                if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to))
                    continue;
                var normalized = KnowledgeOntologyDefaults.NormalizeRelationType(type, ontology);
                if (normalized is null) continue;
                var chunkIdx = ReadFlexibleInt32(r, "evidenceChunkIndex");
                relations.Add(new GraphExtractRelation(normalized, from!, to!, chunkIdx));
            }
        }

        return new GraphExtractPayload(entities, relations);
    }

    /// <summary>
    /// LLM 常把 evidenceChunkIndex 写成 [0]、"0" 或 0.5；TryGetInt32 对非 Number 会抛错。
    /// </summary>
    private static int? ReadFlexibleInt32(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var el))
            return null;
        return ReadFlexibleInt32(el);
    }

    private static int? ReadFlexibleInt32(JsonElement el)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.Number:
                if (el.TryGetInt32(out var i)) return i;
                if (el.TryGetDouble(out var d) && !double.IsNaN(d) && !double.IsInfinity(d))
                    return (int)Math.Round(d);
                return null;
            case JsonValueKind.String:
                var s = el.GetString()?.Trim();
                if (string.IsNullOrWhiteSpace(s)) return null;
                if (int.TryParse(s, out var fromStr)) return fromStr;
                if (double.TryParse(s, out var fromDbl)) return (int)Math.Round(fromDbl);
                return null;
            case JsonValueKind.Array:
                foreach (var item in el.EnumerateArray())
                {
                    var v = ReadFlexibleInt32(item);
                    if (v is not null) return v;
                }
                return null;
            default:
                return null;
        }
    }

    private static string? ReadFlexibleString(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var el))
            return null;
        return ReadJsonScalarAsString(el)?.Trim();
    }

    private static string? ReadJsonScalarAsString(JsonElement el) =>
        el.ValueKind switch
        {
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Number => el.ToString(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Null => null,
            JsonValueKind.Undefined => null,
            JsonValueKind.Array => string.Join("、",
                el.EnumerateArray()
                    .Select(ReadJsonScalarAsString)
                    .Where(x => !string.IsNullOrWhiteSpace(x))),
            JsonValueKind.Object => el.GetRawText(),
            _ => el.ToString()
        };

    private static string ExtractJson(string raw)
    {
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        if (start >= 0 && end > start) return raw[start..(end + 1)];
        return raw;
    }
}
