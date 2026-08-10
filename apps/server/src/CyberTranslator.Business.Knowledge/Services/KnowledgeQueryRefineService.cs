using CyberTranslator.Business.Knowledge.Abstractions;
using System.Text.Json;
using System.Text.RegularExpressions;
using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Business.Knowledge.Services;

/// <summary>AI 问句提炼结果：先理解口语会话，再交给规则扩展/检索。</summary>
public sealed class KnowledgeQueryRefineService : IKnowledgeQueryRefineService
{
    private readonly ILLMClient _llm;
    private readonly KnowledgeOptions _options;
    private readonly ILogger<KnowledgeQueryRefineService> _logger;

    public KnowledgeQueryRefineService(
        ILLMClient llm,
        IOptions<KnowledgeOptions> options,
        ILogger<KnowledgeQueryRefineService> logger)
    {
        _llm = llm;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<KnowledgeRefinedQuery> RefineAsync(
        string question,
        CancellationToken ct,
        IReadOnlyList<KnowledgeCategoryHint>? categories = null,
        IReadOnlyList<KnowledgeChatTurn>? history = null)
    {
        var raw = (question ?? "").Trim();
        if (raw.Length == 0)
            return new KnowledgeRefinedQuery(raw, raw, [], [], [], false);

        var catalog = (categories ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c.Name))
            .GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        var turns = NormalizeHistory(history);
        var hasHistory = turns.Count > 0;

        // 规则兜底（AI 关闭/失败/跳过简单句时使用）
        var rule = KnowledgeQueryAnalyzer.Analyze(raw);
        var ruleRewrite = string.IsNullOrWhiteSpace(rule.EmbedQuery) ? raw : BuildRuleRewrite(rule);
        if (hasHistory && LooksLikeFollowUp(raw))
        {
            var priorUser = turns.LastOrDefault(t =>
                string.Equals(t.Role, "user", StringComparison.OrdinalIgnoreCase))?.Content;
            if (!string.IsNullOrWhiteSpace(priorUser) &&
                !ruleRewrite.Contains(priorUser.Trim(), StringComparison.OrdinalIgnoreCase))
                ruleRewrite = Truncate(priorUser!, 40) + " " + ruleRewrite;
        }

        var ruleFallback = new KnowledgeRefinedQuery(
            raw,
            ruleRewrite,
            rule.EntityTerms.Take(2).ToList(),
            rule.PrimaryTerms.Where(t => !rule.EntityTerms.Contains(t, StringComparer.OrdinalIgnoreCase)).Take(2).ToList(),
            KnowledgeQueryAnalyzer.KnownAliasesOf(rule.EntityTerms)
                .Where(a => rule.EntityTerms.All(e => !string.Equals(e, a, StringComparison.OrdinalIgnoreCase)))
                .Take(2)
                .ToList(),
            UsedAi: false);

        if (!_options.QueryRefineEnabled)
            return AttachHeuristicCategory(ruleFallback, raw, catalog);

        // 有会话上文或追问时不要跳过 AI，否则代词/省略无法还原
        if (_options.QueryRefineSkipSimple
            && !hasHistory
            && !LooksLikeFollowUp(raw)
            && raw.Length <= _options.QueryRefineSimpleMaxChars
            && KnowledgeQueryAnalyzer.HasStrongAnchor(rule)
            && !LooksConversational(raw))
            return AttachHeuristicCategory(ruleFallback, raw, catalog);

        try
        {
            var model = string.IsNullOrWhiteSpace(_options.QueryRefineModel)
                ? _options.ExtractModel
                : _options.QueryRefineModel.Trim();

            var categoryLines = catalog.Count == 0
                ? "（本空间暂无类别清单）"
                : string.Join("\n", catalog.Select((c, i) => $"{i + 1}. {c.Name}"));

            var historyBlock = hasHistory
                ? "最近对话（仅用于理解指代/省略，不要扩科）：\n" + FormatHistoryForPrompt(turns) + "\n"
                : "";

            var prompt = $$"""
你是知识库检索前置的问句理解助手。只做「收窄理解」，不要联想扩科。输出严格 JSON（不要 markdown、不要解释）：
{"rewritten":"简洁检索问句","entities":["唯一核心对象"],"intents":["治疗"],"synonyms":[],"category":"类别名","categoryConfidence":0.0到1.0}

硬性规则：
1. entities 最多 2 个，且必须是用户明确提到的对象（如「湿疹」）。若当前问句是追问（如「那怎么治」「这个有什么注意」），必须结合上文补全指代对象，禁止丢掉上文主题。
2. rewritten 必须是可独立检索的短句（实体+意图），例如「湿疹治疗方法」。禁止写成综述或并列多个病种。
3. synonyms 只允许该实体的别称/异名（如湿疹→湿疮），最多 2 个；没有把握就返回 []。禁止近义病种、上级类目、相关症状凑数。
4. intents 从且仅从中选：治疗、辨证、症状、原因、预防；用户问「怎么治/如何治疗」→["治疗"]。
5. category：必须从下方「本空间类别清单」中原样选择；拿不准时返回空字符串 ""，禁止瞎猜，也不要为了交差填「未分类」。
6. categoryConfidence：明确属于该类用 0.8~1.0；略有把握 0.5~0.7；不确定或 category 为空时填 0~0.4。
7. 宁可少提，不可多提。

本空间类别清单：
{{categoryLines}}

{{historyBlock}}当前用户问题：{{raw}}
""";

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_options.QueryRefineTimeoutSeconds, 3, 60)));

            var llmRaw = await _llm.SendAsync(
                prompt,
                jsonMode: true,
                timeoutCts.Token,
                model: model,
                temperature: 0.1,
                maxTokens: 400);

            using var doc = JsonDocument.Parse(ExtractJson(llmRaw));
            var root = doc.RootElement;
            var rewritten = root.TryGetProperty("rewritten", out var rw) ? rw.GetString()?.Trim() : null;
            var entities = ReadStrings(root, "entities");
            var intents = ReadStrings(root, "intents");
            var synonyms = ReadStrings(root, "synonyms");
            var categoryName = root.TryGetProperty("category", out var catEl) ? catEl.GetString()?.Trim() : null;
            double? categoryConfidence = null;
            if (root.TryGetProperty("categoryConfidence", out var confEl) &&
                confEl.ValueKind is JsonValueKind.Number)
                categoryConfidence = confEl.GetDouble();

            if (entities.Count == 0 && string.IsNullOrWhiteSpace(rewritten))
            {
                _logger.LogWarning("Query refine returned empty; using rule fallback. raw={Raw}", raw);
                return AttachHeuristicCategory(ruleFallback with { Error = "empty_ai" }, raw, catalog);
            }

            // 以规则抽出的实体为锚：丢掉 AI 联想出来的无关病种
            // 有上文时放宽：允许沿用上文主题实体
            var anchorEntities = rule.EntityTerms.ToList();
            if (hasHistory && anchorEntities.Count == 0)
            {
                foreach (var t in turns.Where(x => string.Equals(x.Role, "user", StringComparison.OrdinalIgnoreCase)).TakeLast(2))
                {
                    var prior = KnowledgeQueryAnalyzer.Analyze(t.Content);
                    foreach (var e in prior.EntityTerms.Take(2))
                        if (anchorEntities.All(a => !string.Equals(a, e, StringComparison.OrdinalIgnoreCase)))
                            anchorEntities.Add(e);
                }
            }

            entities = ClampToAnchorEntities(entities, anchorEntities);
            if (entities.Count == 0 && anchorEntities.Count > 0)
                entities = anchorEntities.Take(2).ToList();

            // 同义：仅保留「锚实体」在词典同义组内的别称，防止皮炎/痤疮等漂移
            synonyms = FilterSynonymsForEntities(synonyms, entities);
            foreach (var alias in KnowledgeQueryAnalyzer.KnownAliasesOf(entities).Take(2))
                if (synonyms.All(x => !string.Equals(x, alias, StringComparison.OrdinalIgnoreCase))
                    && entities.All(x => !string.Equals(x, alias, StringComparison.OrdinalIgnoreCase)))
                    synonyms.Add(alias);

            intents = intents.Take(2).ToList();
            if (intents.Count == 0)
            {
                var ruleIntent = rule.PrimaryTerms
                    .FirstOrDefault(t => !rule.EntityTerms.Contains(t, StringComparer.OrdinalIgnoreCase));
                if (!string.IsNullOrWhiteSpace(ruleIntent))
                    intents.Add(ruleIntent);
            }

            if (string.IsNullOrWhiteSpace(rewritten))
                rewritten = entities.Count > 0
                    ? string.Join("", entities) + (intents.Count > 0 ? intents[0] : "")
                    : raw;
            else
                rewritten = SanitizeRewritten(rewritten!, entities);

            // 仅认清单内明确类别或问句关键词命中；不再默认落到「未分类」（否则检索会滤掉已分类资料）
            var matched = MatchCategory(categoryName, catalog)
                          ?? MatchCategoryByKeyword(raw + " " + rewritten, catalog);
            if (matched is not null
                && string.Equals(matched.Name, "未分类", StringComparison.OrdinalIgnoreCase))
            {
                matched = null;
                categoryConfidence = Math.Min(categoryConfidence ?? 0.2, 0.2);
            }
            else if (matched is not null && categoryConfidence is null)
            {
                // AI 原样点名略高；仅关键词兜底偏低（通常不会触发硬过滤）
                categoryConfidence = MatchCategory(categoryName, catalog) is not null ? 0.7 : 0.4;
            }

            return new KnowledgeRefinedQuery(
                raw,
                rewritten!,
                entities.Take(2).ToList(),
                intents.Take(2).ToList(),
                synonyms.Take(2).ToList(),
                UsedAi: true,
                CategoryId: matched?.Id,
                CategoryName: matched?.Name,
                CategoryConfidence: categoryConfidence);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("Query refine timed out; using rule fallback. raw={Raw}", raw);
            return AttachHeuristicCategory(ruleFallback with { Error = "timeout" }, raw, catalog);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Query refine via LLM failed; using rule fallback.");
            return AttachHeuristicCategory(ruleFallback with { Error = ex.GetType().Name }, raw, catalog);
        }
    }

    private static List<KnowledgeChatTurn> NormalizeHistory(IReadOnlyList<KnowledgeChatTurn>? history)
    {
        if (history is null || history.Count == 0) return [];
        var list = new List<KnowledgeChatTurn>();
        foreach (var turn in history.TakeLast(6))
        {
            var role = (turn.Role ?? "").Trim().ToLowerInvariant();
            if (role is not ("user" or "assistant")) continue;
            var content = (turn.Content ?? "").Trim();
            if (content.Length == 0) continue;
            if (content.Length > 500) content = content[..500] + "…";
            list.Add(new KnowledgeChatTurn(role, content));
        }

        return list;
    }

    private static string FormatHistoryForPrompt(IReadOnlyList<KnowledgeChatTurn> turns)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var t in turns)
        {
            var label = string.Equals(t.Role, "user", StringComparison.OrdinalIgnoreCase) ? "用户" : "助手";
            sb.AppendLine($"{label}：{t.Content}");
        }

        return sb.ToString().TrimEnd();
    }

    private static bool LooksLikeFollowUp(string raw)
    {
        if (raw.Length <= 18) return true;
        ReadOnlySpan<string> markers =
        [
            "那", "呢", "这个", "那个", "上面", "刚才", "继续", "还有呢", "然后呢",
            "怎么治", "如何治", "注意事项", "怎么办", "为什么"
        ];
        foreach (var m in markers)
        {
            if (raw.Contains(m, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max].Trim() + "…";

    private static KnowledgeRefinedQuery AttachHeuristicCategory(
        KnowledgeRefinedQuery baseQuery, string raw, IReadOnlyList<KnowledgeCategoryHint> catalog)
    {
        if (catalog.Count == 0) return baseQuery;
        // 仅问句含类别名时才带类别；不默认「未分类」
        var matched = MatchCategoryByKeyword(raw, catalog);
        return baseQuery with
        {
            CategoryId = matched?.Id,
            CategoryName = matched?.Name,
            CategoryConfidence = matched is null ? null : 0.4
        };
    }

    private static KnowledgeCategoryHint? MatchCategory(string? name, IReadOnlyList<KnowledgeCategoryHint> catalog)
    {
        if (string.IsNullOrWhiteSpace(name) || catalog.Count == 0) return null;
        return catalog.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    private static KnowledgeCategoryHint? MatchCategoryByKeyword(string raw, IReadOnlyList<KnowledgeCategoryHint> catalog)
    {
        if (catalog.Count == 0) return null;
        // 问句直接包含类别名时优先命中（排除「未分类」）
        KnowledgeCategoryHint? best = null;
        foreach (var c in catalog)
        {
            if (string.Equals(c.Name, "未分类", StringComparison.Ordinal)) continue;
            if (raw.Contains(c.Name, StringComparison.OrdinalIgnoreCase))
            {
                if (best is null || c.Name.Length > best.Name.Length)
                    best = c;
            }
        }

        return best;
    }

    private static List<string> ClampToAnchorEntities(List<string> aiEntities, IReadOnlyList<string> ruleEntities)
    {
        if (ruleEntities.Count == 0)
            return aiEntities.Take(2).ToList();

        var allowed = new HashSet<string>(KnowledgeQueryAnalyzer.KnownAliasesOf(ruleEntities), StringComparer.OrdinalIgnoreCase);
        foreach (var e in ruleEntities)
            allowed.Add(e);

        var kept = aiEntities
            .Where(e => allowed.Contains(e) || ruleEntities.Any(r =>
                e.Contains(r, StringComparison.OrdinalIgnoreCase) ||
                r.Contains(e, StringComparison.OrdinalIgnoreCase)))
            .Take(2)
            .ToList();

        // AI 全跑偏时，直接用规则实体
        return kept.Count > 0 ? kept : ruleEntities.Take(2).ToList();
    }

    private static List<string> FilterSynonymsForEntities(List<string> synonyms, IReadOnlyList<string> entities)
    {
        if (entities.Count == 0) return [];
        var allowed = new HashSet<string>(KnowledgeQueryAnalyzer.KnownAliasesOf(entities), StringComparer.OrdinalIgnoreCase);
        // 去掉实体自身
        foreach (var e in entities)
            allowed.Remove(e);
        return synonyms
            .Where(s => allowed.Contains(s))
            .Take(2)
            .ToList();
    }

    private static string SanitizeRewritten(string rewritten, IReadOnlyList<string> entities)
    {
        if (entities.Count == 0) return rewritten;
        // 改写里若完全不含任何锚实体，回退为「实体+治疗」式短句，避免模型写成多病综述
        if (entities.Any(e => rewritten.Contains(e, StringComparison.OrdinalIgnoreCase)))
            return rewritten.Length > 40 ? rewritten[..40].Trim() : rewritten;
        return entities[0] + "治疗方法";
    }

    private static string BuildRuleRewrite(KnowledgeQueryAnalyzer.QueryAnalysis rule)
    {
        if (rule.EntityTerms.Count == 0) return rule.Raw;
        var intent = rule.PrimaryTerms.FirstOrDefault(t => !rule.EntityTerms.Contains(t, StringComparer.OrdinalIgnoreCase));
        return string.IsNullOrWhiteSpace(intent)
            ? string.Join(" ", rule.EntityTerms)
            : $"{string.Join(" ", rule.EntityTerms)}{intent}";
    }

    private static bool LooksConversational(string raw) =>
        raw.Contains('我', StringComparison.Ordinal)
        || raw.Contains("告诉", StringComparison.Ordinal)
        || raw.Contains("请问", StringComparison.Ordinal)
        || raw.Contains("帮我", StringComparison.Ordinal)
        || raw.Contains("一下", StringComparison.Ordinal)
        || raw.Length > 16;

    private static List<string> ReadStrings(JsonElement root, string name)
    {
        var list = new List<string>();
        if (!root.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array)
            return list;
        foreach (var item in arr.EnumerateArray())
        {
            var s = item.GetString()?.Trim();
            if (string.IsNullOrWhiteSpace(s) || s.Length < 2) continue;
            if (list.Any(x => string.Equals(x, s, StringComparison.OrdinalIgnoreCase))) continue;
            list.Add(s);
        }

        return list;
    }

    private static string ExtractJson(string raw)
    {
        raw = raw.Trim();
        var fence = Regex.Match(raw, @"```(?:json)?\s*([\s\S]*?)```", RegexOptions.IgnoreCase);
        if (fence.Success) raw = fence.Groups[1].Value.Trim();
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        if (start >= 0 && end > start)
            return raw[start..(end + 1)];
        return raw;
    }
}
