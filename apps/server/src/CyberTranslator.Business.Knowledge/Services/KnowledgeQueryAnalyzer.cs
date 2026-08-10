using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Abstractions;
using System.Text;

namespace CyberTranslator.Business.Knowledge.Services;

/// <summary>
/// 知识库查询词抽取与同义词扩展。解决「整句 LIKE」失效、口语/文献术语不对齐。
/// </summary>
public static class KnowledgeQueryAnalyzer
{
    private static readonly HashSet<string> Stopwords = new(StringComparer.OrdinalIgnoreCase)
    {
        "怎么", "怎样", "如何", "什么", "哪些", "哪个", "为什么", "为何",
        "的", "了", "吗", "呢", "啊", "吧", "嘛", "呀", "么",
        "是", "有", "和", "与", "或", "及", "等", "被", "把", "让", "给",
        "我", "你", "您", "他", "她", "它", "我们", "你们",
        "请", "帮", "帮我", "一下", "这个", "那个", "一种", "一些",
        "可以", "能否", "是否", "多少", "几个", "关于", "对于",
        "我想", "我要", "请问", "告诉", "告诉我", "介绍", "说明", "解释",
        "how", "what", "why", "which", "where", "when", "the", "a", "an", "is", "are", "to", "of", "in", "on", "for"
    };

    /// <summary>意图词（治法/辨证等）：alone 不能证明与问句病种相关。</summary>
    private static readonly HashSet<string> IntentTerms = new(StringComparer.OrdinalIgnoreCase)
    {
        "治疗", "治法", "方药", "用药", "疗法", "处方", "内服", "外用",
        "辨证", "证型", "证候", "病机",
        "症状", "临床表现", "表现", "体征",
        "原因", "病因", "诱因", "发病机制",
        "预防", "护理", "调护", "忌口",
        "怎么", "怎样", "如何"
    };

    /// <summary>同义组：病种组勿扩得过宽（如皮炎≠湿疹）。</summary>
    private static readonly string[][] SynonymGroups =
    [
        ["湿疹", "湿疮", "湿疡"],
        ["治疗", "治法", "方药", "用药", "疗法", "处方", "内服", "外用"],
        ["辨证", "证型", "证候", "病机"],
        ["症状", "临床表现", "表现", "体征"],
        ["原因", "病因", "诱因", "发病机制"],
        ["预防", "护理", "调护", "忌口"],
        ["痤疮", "青春痘", "粉刺"],
        ["哮喘", "慢阻肺", "copd"],
        ["心衰", "心力衰竭"],
        ["脱发", "斑秃", "少发"]
    ];

    private static readonly List<string> DictionaryTerms = BuildDictionary();

    private static List<string> BuildDictionary()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in SynonymGroups)
        foreach (var t in g)
            if (t.Length >= 2)
                set.Add(t);

        foreach (var extra in new[]
                 {
                     "皮肤科", "外科", "五官科", "内科", "方剂", "验方", "中医", "西医",
                     "板块", "章节", "病症"
                 })
            set.Add(extra);

        return set.OrderByDescending(x => x.Length).ToList();
    }

    public sealed record QueryAnalysis(
        string Raw,
        IReadOnlyList<string> PrimaryTerms,
        IReadOnlyList<string> EntityTerms,
        IReadOnlyList<string> ExpandedTerms,
        string EmbedQuery);

    public static QueryAnalysis Analyze(string? query)
    {
        var raw = (query ?? "").Trim();
        if (raw.Length == 0)
            return new QueryAnalysis(raw, [], [], [], raw);

        var primary = ExtractTerms(raw);
        var entities = primary.Where(t => !IntentTerms.Contains(t)).ToList();
        var expanded = Expand(primary);
        var embedParts = new List<string> { raw };
        foreach (var t in Expand(entities))
            if (!raw.Contains(t, StringComparison.OrdinalIgnoreCase))
                embedParts.Add(t);
        return new QueryAnalysis(raw, primary, entities, expanded, string.Join(" ", embedParts));
    }

    /// <summary>
    /// 合并 AI 提炼结果与规则分词：实体/改写以 AI（经锚点约束）为主；扩展同义仅限实体别称，不把意图词的宽同义塞进嵌入。
    /// </summary>
    public static QueryAnalysis FromRefined(KnowledgeRefinedQuery refined)
    {
        var raw = refined.Raw?.Trim() ?? "";
        var rule = Analyze(raw);

        var entities = new List<string>();
        foreach (var e in refined.Entities ?? [])
            if (!string.IsNullOrWhiteSpace(e) && e.Trim().Length >= 2
                && !IntentTerms.Contains(e.Trim())
                && !Stopwords.Contains(e.Trim())
                && entities.All(x => !string.Equals(x, e.Trim(), StringComparison.OrdinalIgnoreCase)))
                entities.Add(e.Trim());
        foreach (var e in rule.EntityTerms)
            if (entities.All(x => !string.Equals(x, e, StringComparison.OrdinalIgnoreCase)))
                entities.Add(e);
        entities = entities.Take(2).ToList();

        var intents = new List<string>();
        foreach (var i in refined.Intents ?? [])
        {
            var t = (i ?? "").Trim();
            if (t.Length < 2) continue;
            if (t.Contains("治疗", StringComparison.Ordinal) || t.Contains("治法", StringComparison.Ordinal))
                t = "治疗";
            else if (t.Contains("辨证", StringComparison.Ordinal))
                t = "辨证";
            else if (t.Contains("症状", StringComparison.Ordinal))
                t = "症状";
            else if (t.Contains("原因", StringComparison.Ordinal) || t.Contains("病因", StringComparison.Ordinal))
                t = "原因";
            else if (t.Contains("预防", StringComparison.Ordinal))
                t = "预防";
            else if (!IntentTerms.Contains(t))
                continue;
            if (intents.All(x => !string.Equals(x, t, StringComparison.OrdinalIgnoreCase)))
                intents.Add(t);
        }

        foreach (var t in rule.PrimaryTerms.Where(IntentTerms.Contains))
            if (intents.All(x => !string.Equals(x, t, StringComparison.OrdinalIgnoreCase)))
                intents.Add(t);
        intents = intents.Take(2).ToList();

        var primary = entities.Concat(intents).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (primary.Count == 0)
            primary = rule.PrimaryTerms.ToList();

        // 扩展：实体别称 + 意图组；不再把规则对整句的杂散 n-gram 全塞进来
        var expanded = new HashSet<string>(Expand(entities), StringComparer.OrdinalIgnoreCase);
        foreach (var intent in intents)
        foreach (var g in Expand(new[] { intent }))
            expanded.Add(g);
        foreach (var s in refined.Synonyms ?? [])
            if (!string.IsNullOrWhiteSpace(s) && s.Trim().Length >= 2
                && KnownAliasesOf(entities).Contains(s.Trim(), StringComparer.OrdinalIgnoreCase))
                expanded.Add(s.Trim());

        var rewritten = string.IsNullOrWhiteSpace(refined.Rewritten) ? raw : refined.Rewritten.Trim();
        // 嵌入只用改写句 + 锚实体（及 1~2 个别称），避免同义堆叠导致向量漂到邻近病种
        var embedParts = new List<string> { rewritten };
        foreach (var e in entities)
            if (!rewritten.Contains(e, StringComparison.OrdinalIgnoreCase))
                embedParts.Add(e);
        foreach (var alias in KnownAliasesOf(entities).Where(a =>
                     entities.All(e => !string.Equals(e, a, StringComparison.OrdinalIgnoreCase))).Take(2))
            if (!rewritten.Contains(alias, StringComparison.OrdinalIgnoreCase))
                embedParts.Add(alias);

        return new QueryAnalysis(
            raw,
            primary,
            entities.Count > 0 ? entities : rule.EntityTerms,
            expanded.OrderByDescending(x => x.Length).ToList(),
            string.Join(" ", embedParts));
    }

    /// <summary>实体及其词典同义组内全部别称（含自身）。</summary>
    public static IReadOnlyList<string> KnownAliasesOf(IEnumerable<string> entities)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in entities)
        {
            if (string.IsNullOrWhiteSpace(e)) continue;
            set.Add(e.Trim());
            foreach (var group in SynonymGroups)
            {
                if (!group.Any(g => string.Equals(g, e.Trim(), StringComparison.OrdinalIgnoreCase)))
                    continue;
                foreach (var g in group)
                    set.Add(g);
            }
        }

        return set.ToList();
    }

    public static IReadOnlyList<string> ExtractTerms(string text)
    {
        var found = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var s = text.Trim();
        if (s.Length == 0) return found;

        var i = 0;
        while (i < s.Length)
        {
            var matched = false;
            foreach (var term in DictionaryTerms)
            {
                if (i + term.Length > s.Length) continue;
                if (string.Compare(s, i, term, 0, term.Length, StringComparison.OrdinalIgnoreCase) != 0)
                    continue;
                if (!Stopwords.Contains(term) && seen.Add(term))
                    found.Add(term);
                i += term.Length;
                matched = true;
                break;
            }

            if (matched) continue;

            if (IsCjk(s[i]))
            {
                var start = i;
                while (i < s.Length && IsCjk(s[i])) i++;
                CollectCjkNgrams(s[start..i], found, seen);
                continue;
            }

            if (char.IsLetterOrDigit(s[i]))
            {
                var start = i;
                while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '-' || s[i] == '_')) i++;
                var word = s[start..i];
                if (word.Length >= 2 && !Stopwords.Contains(word) && seen.Add(word))
                    found.Add(word);
                continue;
            }

            i++;
        }

        if (found.Count == 0 && s.Length is >= 2 and <= 40 && !Stopwords.Contains(s))
            found.Add(s);

        return found;
    }

    private static void CollectCjkNgrams(string run, List<string> found, HashSet<string> seen)
    {
        if (run.Length < 2) return;

        // 优先词典最长匹配（避免「告诉我湿疹」整段糊成「我湿疹」）
        var i = 0;
        var residual = new StringBuilder();
        while (i < run.Length)
        {
            var matched = false;
            foreach (var term in DictionaryTerms)
            {
                if (i + term.Length > run.Length) continue;
                if (string.Compare(run, i, term, 0, term.Length, StringComparison.OrdinalIgnoreCase) != 0)
                    continue;
                FlushResidual(residual, found, seen);
                if (!Stopwords.Contains(term) && seen.Add(term))
                    found.Add(term);
                i += term.Length;
                matched = true;
                break;
            }

            if (matched) continue;

            if (Stopwords.Any(sw =>
                    sw.Length >= 1 && i + sw.Length <= run.Length &&
                    string.Compare(run, i, sw, 0, sw.Length, StringComparison.OrdinalIgnoreCase) == 0))
            {
                FlushResidual(residual, found, seen);
                var sw = Stopwords
                    .Where(x => x.Length >= 1 && i + x.Length <= run.Length &&
                                string.Compare(run, i, x, 0, x.Length, StringComparison.OrdinalIgnoreCase) == 0)
                    .OrderByDescending(x => x.Length)
                    .First();
                i += sw.Length;
                continue;
            }

            residual.Append(run[i]);
            i++;
        }

        FlushResidual(residual, found, seen);
    }

    private static void FlushResidual(StringBuilder residual, List<string> found, HashSet<string> seen)
    {
        if (residual.Length == 0) return;
        var part = residual.ToString();
        residual.Clear();
        part = part.Trim();
        if (part.Length < 2 || Stopwords.Contains(part)) return;

        // 残留再跑一遍词典
        var j = 0;
        while (j < part.Length)
        {
            var hit = false;
            foreach (var term in DictionaryTerms)
            {
                if (j + term.Length > part.Length) continue;
                if (string.Compare(part, j, term, 0, term.Length, StringComparison.OrdinalIgnoreCase) != 0)
                    continue;
                if (!Stopwords.Contains(term) && seen.Add(term))
                    found.Add(term);
                j += term.Length;
                hit = true;
                break;
            }

            if (hit) continue;

            if (part.Length - j <= 6)
            {
                var rest = part[j..];
                if (rest.Length >= 2 && !Stopwords.Contains(rest) && seen.Add(rest))
                    found.Add(rest);
                break;
            }

            // 2~4 字滑动，优先更长
            var added = false;
            for (var n = Math.Min(4, part.Length - j); n >= 2; n--)
            {
                var gram = part.Substring(j, n);
                if (Stopwords.Contains(gram)) continue;
                if (seen.Add(gram))
                    found.Add(gram);
                j += n;
                added = true;
                break;
            }

            if (!added) j++;
        }
    }

    public static IReadOnlyList<string> Expand(IReadOnlyList<string> primary)
    {
        var set = new HashSet<string>(primary, StringComparer.OrdinalIgnoreCase);
        foreach (var term in primary)
        {
            foreach (var group in SynonymGroups)
            {
                if (!group.Any(g => string.Equals(g, term, StringComparison.OrdinalIgnoreCase)))
                    continue;
                foreach (var g in group)
                    set.Add(g);
            }
        }

        return set.OrderByDescending(x => x.Length).ToList();
    }

    /// <summary>
    /// 术语命中分：0~1。有实体锚点时必须命中实体（或其同义），意图词只作加分。
    /// </summary>
    public static double TermHitScore(string content, QueryAnalysis analysis)
    {
        if (string.IsNullOrEmpty(content) || analysis.PrimaryTerms.Count == 0)
            return 0;

        var entityTerms = analysis.EntityTerms;
        var intentTerms = analysis.PrimaryTerms.Where(t => IntentTerms.Contains(t)).ToList();

        double ScoreTerms(IReadOnlyList<string> terms)
        {
            if (terms.Count == 0) return 0;
            var hits = 0;
            var syn = 0;
            foreach (var t in terms)
            {
                if (content.Contains(t, StringComparison.OrdinalIgnoreCase))
                {
                    hits++;
                    continue;
                }

                var group = SynonymGroups.FirstOrDefault(g =>
                    g.Any(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase)));
                if (group != null && group.Any(g => content.Contains(g, StringComparison.OrdinalIgnoreCase)))
                    syn++;
            }

            if (hits == 0 && syn == 0) return 0;
            return Math.Clamp((hits * 0.9 + syn * 0.55) / terms.Count, 0, 1);
        }

        if (entityTerms.Count > 0)
        {
            var entityScore = ScoreTerms(entityTerms);
            if (entityScore <= 0)
                return 0;

            var intentScore = intentTerms.Count == 0 ? 0.35 : ScoreTerms(intentTerms);
            return Math.Clamp(entityScore * 0.75 + intentScore * 0.25, 0, 1);
        }

        return ScoreTerms(analysis.PrimaryTerms);
    }

    public static bool HasStrongAnchor(QueryAnalysis analysis) =>
        analysis.EntityTerms.Any(t => t.Length >= 2 && !Stopwords.Contains(t));

    private static bool IsCjk(char c) =>
        c is >= '\u4e00' and <= '\u9fff'
            or >= '\u3400' and <= '\u4dbf'
            or >= '\uf900' and <= '\ufaff';
}
