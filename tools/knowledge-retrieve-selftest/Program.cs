using System.Data;
using System.Text;
using CyberTranslator.Business.Knowledge.Services;
using Microsoft.Data.SqlClient;

// 离线自检：模拟纯检索融合打分（无向量时纯术语+小节扩展）
Console.OutputEncoding = Encoding.UTF8;
var cs = args.Length > 0
    ? args[0]
    : "Data Source=.;Initial Catalog=CyberTranslator;Integrated Security=True;Encrypt=False;Trust Server Certificate=True";

var queries = args.Length > 1
    ? args.Skip(1).ToArray()
    : ["湿疹", "湿疹怎么治疗", "青春痘", "心力衰竭"];

await using var conn = new SqlConnection(cs);
await conn.OpenAsync();

var chunks = new List<(Guid Id, int Idx, string Content, string? Heading, string? Prov)>();
await using (var cmd = new SqlCommand("""
    SELECT Id, ChunkIndex, Content, HeadingPath, ProvenanceLabel
    FROM KnowledgeChunk
    WHERE ChunkRole IS NULL OR ChunkRole = N'child'
    ORDER BY ChunkIndex
    """, conn))
await using (var r = await cmd.ExecuteReaderAsync())
{
    while (await r.ReadAsync())
    {
        chunks.Add((
            r.GetGuid(0),
            r.GetInt32(1),
            r.GetString(2),
            r.IsDBNull(3) ? null : r.GetString(3),
            r.IsDBNull(4) ? null : r.GetString(4)));
    }
}

Console.WriteLine($"Loaded {chunks.Count} child chunks.\n");
const double minFinal = 0.42;
var fail = 0;

foreach (var q in queries)
{
    var analysis = KnowledgeQueryAnalyzer.Analyze(q);
    Console.WriteLine($"=== Q: {q}");
    Console.WriteLine($"  entities=[{string.Join(',', analysis.EntityTerms)}] embed={analysis.EmbedQuery}");

    var termById = new Dictionary<Guid, double>();
    var fusedById = new Dictionary<Guid, double>();
    foreach (var c in chunks)
    {
        var scoreText = string.Join('\n', new[] { c.Content, c.Heading ?? "", c.Prov ?? "" }.Where(s => !string.IsNullOrWhiteSpace(s)));
        var term = KnowledgeQueryAnalyzer.TermHitScore(scoreText, analysis);
        termById[c.Id] = term;
        fusedById[c.Id] = term; // 离线无向量：术语分即融合分
    }

    if (KnowledgeQueryAnalyzer.HasStrongAnchor(analysis))
    {
        var seeds = termById.Where(kv => kv.Value > 0).Select(kv => kv.Key).ToList();
        var lite = chunks.Select(c => new KnowledgeChunkEntityLite(c.Id, c.Idx, c.Content)).ToList();
        var expanded = KnowledgeSectionHelper.ExpandSectionNeighbors(lite, seeds);
        foreach (var id in expanded)
        {
            if (termById.GetValueOrDefault(id) > 0) continue;
            var seedTerm = seeds.Select(s => termById[s]).DefaultIfEmpty(0.6).Max();
            var seedFused = seeds.Select(s => fusedById[s]).DefaultIfEmpty(0.7).Max();
            var inherited = Math.Max(0.55, seedTerm * 0.85);
            termById[id] = inherited;
            fusedById[id] = Math.Max(inherited, seedFused * 0.92);
        }
    }

    var top = chunks
        .Select(c => (c, Score: fusedById[c.Id], Term: termById[c.Id]))
        .Where(x =>
        {
            if (KnowledgeQueryAnalyzer.HasStrongAnchor(analysis) && x.Term <= 0) return false;
            return x.Score >= minFinal;
        })
        .OrderByDescending(x => x.Score)
        .ThenByDescending(x => x.Term)
        .Take(8)
        .ToList();

    if (top.Count == 0)
    {
        Console.WriteLine("  (no hits)");
        if (q.Contains("湿疹")) fail++;
        continue;
    }

    var i = 1;
    foreach (var (c, score, term) in top)
    {
        var head = c.Content.Replace("\r", " ").Replace("\n", " ");
        if (head.Length > 90) head = head[..90] + "…";
        Console.WriteLine($"  [{i++}] idx={c.Idx} score={score:F3} term={term:F3} | {head}");
    }

    // 验收：湿疹相关问句 top 结果应含湿疹/湿疮/其辨证方药，且前3名不应出现无关病种标题
    if (q.Contains("湿疹", StringComparison.Ordinal))
    {
        var top3 = top.Take(3).ToList();
        var ok = top3.Any(t =>
            t.c.Content.Contains("湿疹", StringComparison.Ordinal) ||
            t.c.Content.Contains("湿疮", StringComparison.Ordinal) ||
            (t.c.Content.Contains("辨证", StringComparison.Ordinal) && t.c.Idx <= 2));
        var bad = top3.Count(t =>
            t.c.Content.Contains("青春痘", StringComparison.Ordinal) ||
            t.c.Content.Contains("带状疱疹", StringComparison.Ordinal) ||
            t.c.Content.Contains("心力衰竭", StringComparison.Ordinal) ||
            t.c.Content.Contains("慢阻肺", StringComparison.Ordinal));
        // 前两名应落在湿疹小节（idx 1-2）或湿疮（11-12）
        var inSection = top3.Count(t => t.c.Idx is >= 1 and <= 2 or >= 11 and <= 12);
        if (!ok || bad > 0 || inSection < 2)
        {
            Console.WriteLine($"  FAIL: eczema relevance gate (inSection={inSection}, bad={bad})");
            fail++;
        }
        else Console.WriteLine("  PASS");
    }

    if (q.Contains("青春痘", StringComparison.Ordinal))
    {
        var bad = top.Take(2).Any(t => t.c.Content.Contains("湿疹", StringComparison.Ordinal) && t.c.Idx <= 2);
        var ok = top.Take(2).Any(t => t.c.Idx is >= 3 and <= 6);
        if (!ok || bad)
        {
            Console.WriteLine("  FAIL: acne section polluted");
            fail++;
        }
        else Console.WriteLine("  PASS");
    }

    Console.WriteLine();
}

Console.WriteLine(fail == 0 ? "ALL CHECKS PASSED" : $"FAILED ({fail})");
Environment.Exit(fail == 0 ? 0 : 1);
