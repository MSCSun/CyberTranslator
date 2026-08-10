using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Abstractions;
using System.Text;
using System.Text.RegularExpressions;

namespace CyberTranslator.Business.Knowledge.Services;

/// <summary>
/// 跨行业证据保真：从检索片段抽取「名称/代号 + 数值 + 单位」等结构化事实，
/// 校验回答是否漏项、改数、臆造解说；失败则回填原文密集事实块。
/// 适用于药方、BOM、规格参数、法规条款剂量、配置清单等，不绑定某一行业。
/// </summary>
public static partial class KnowledgeEvidenceFidelity
{
    /// <summary>
    /// 键 + 数值 + 单位。键可为中文名或英文/型号片段。
    /// 例：生地20g、电压 220V、误差≤0.5%、SKU-A 12件、第3条 500元
    /// </summary>
    [GeneratedRegex(
        @"(?<key>[\u4e00-\u9fffA-Za-z][\u4e00-\u9fffA-Za-z0-9\-_/]{1,24}?)\s*[（(：:=\s]*\s*(?<num>\d+(?:\.\d+)?)\s*(?<unit>g|克|mg|μg|ug|kg|t|吨|ml|mL|L|升|%|％|mm|cm|m|km|μm|um|V|A|W|kW|Hz|MPa|kPa|Pa|dB|℃|°C|K|元|万元|美元|人|次|天|日|小时|h|分钟|min|秒|s|条|项|款|节|页|件|台|套|个|只|箱|包)\s*[）)]?",
        RegexOptions.IgnoreCase)]
    private static partial Regex QuantFactRegex();

    /// <summary>带结构化清单语义的标题行（行业中立）。</summary>
    [GeneratedRegex(
        @"^(?:#{1,3}\s*)?(?:【)?(?<title>方药|用药|处方|药方|配方|材料|物料|清单|列表|明细|规格|参数|指标|配置|设置|条款|条文|步骤|流程|BOM|Spec|Parameters|Ingredients|Materials|Checklist)(?:】)?[：:\s]*.*$",
        RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex StructuredHeadingRegex();

    public sealed record FidelityResult(string Answer, bool Patched, string? Detail);

    public sealed record QuantFact(string Key, double Number, string Unit, string Raw);

    public static bool EvidenceHasStructuredFacts(IEnumerable<string> evidenceTexts)
    {
        var text = string.Join('\n', evidenceTexts.Where(t => !string.IsNullOrWhiteSpace(t)));
        return ExtractFacts(text).Count >= 3
               || StructuredHeadingRegex().IsMatch(text);
    }

    /// <summary>兼容旧调用名。</summary>
    public static bool EvidenceHasFormula(IEnumerable<string> evidenceTexts) =>
        EvidenceHasStructuredFacts(evidenceTexts);

    public static FidelityResult Enforce(string answer, IReadOnlyList<string> evidenceTexts)
    {
        if (string.IsNullOrWhiteSpace(answer) || evidenceTexts.Count == 0)
            return new FidelityResult(answer, false, null);

        var evidence = string.Join("\n", evidenceTexts.Where(t => !string.IsNullOrWhiteSpace(t)));
        var evidenceFacts = ExtractFacts(evidence);
        if (evidenceFacts.Count < 3)
            return new FidelityResult(answer, false, null);

        var evidenceMap = ToMap(evidenceFacts);
        var answerMap = ToMap(ExtractFacts(answer));
        var blocks = ExtractStructuredBlocks(evidence);
        var issues = new List<string>();

        foreach (var (key, fact) in answerMap)
        {
            if (!TryFindEvidenceFact(evidenceMap, key, out var ev))
            {
                if (evidenceMap.Count >= 4)
                    issues.Add($"越界数值项：{fact.Raw}");
                continue;
            }

            if (!SameUnit(ev.Unit, fact.Unit) || Math.Abs(ev.Number - fact.Number) >= 0.01)
                issues.Add($"数值不符：{key} 证据{FormatFact(ev)} / 回答{FormatFact(fact)}");
        }

        if (evidenceMap.Count >= 4)
        {
            var covered = evidenceMap.Keys.Count(k =>
                answer.Contains(k, StringComparison.OrdinalIgnoreCase)
                || answerMap.ContainsKey(k)
                || answerMap.Keys.Any(ak => KeysLooselyMatch(k, ak)));
            var ratio = (double)covered / evidenceMap.Count;
            if (ratio < 0.7)
                issues.Add($"漏项：证据{evidenceMap.Count}项，回答约覆盖{covered}项");
        }

        if (blocks.Count > 0 && LooksLikeInventedGlosses(answer, evidenceMap.Keys))
            issues.Add("疑似添加原文没有的逐项解说");

        if (issues.Count == 0)
            return new FidelityResult(answer, false, null);

        var verbatim = blocks.Count > 0
            ? blocks.OrderByDescending(CountFactsIn).ThenByDescending(b => b.Length).First()
            : string.Join("、", evidenceFacts.Select(f => f.Raw));

        var sb = new StringBuilder();
        var stripped = StripUnreliableStructuredSections(answer);
        if (!string.IsNullOrWhiteSpace(stripped))
        {
            sb.AppendLine(stripped.Trim());
            sb.AppendLine();
        }

        sb.AppendLine("【原文结构化内容（证据保真校正，以下为资料照录）】");
        sb.AppendLine(verbatim.Trim());
        sb.AppendLine();
        sb.AppendLine("（说明：模型回答对清单/参数/数值有删减、改写或添加原文没有的解释，已用检索片段原文覆盖。请以原文为准。）");

        return new FidelityResult(sb.ToString().Trim(), true, string.Join("；", issues));
    }

    public static List<QuantFact> ExtractFacts(string text)
    {
        var list = new List<QuantFact>();
        if (string.IsNullOrWhiteSpace(text)) return list;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match m in QuantFactRegex().Matches(text))
        {
            var key = NormalizeKey(m.Groups["key"].Value);
            if (key.Length < 2 || IsNoiseKey(key)) continue;
            if (!double.TryParse(m.Groups["num"].Value, out var num)) continue;
            var unit = m.Groups["unit"].Value;
            var raw = $"{key}{TrimNum(num)}{unit}";
            var mapKey = key;
            if (!seen.Add(mapKey)) continue;
            list.Add(new QuantFact(key, num, unit, raw));
        }

        return list;
    }

    private static bool TryFindEvidenceFact(
        Dictionary<string, QuantFact> evidenceMap, string answerKey, out QuantFact ev)
    {
        if (evidenceMap.TryGetValue(answerKey, out ev!))
            return true;
        foreach (var kv in evidenceMap)
        {
            if (KeysLooselyMatch(kv.Key, answerKey))
            {
                ev = kv.Value;
                return true;
            }
        }

        ev = default!;
        return false;
    }

    private static bool KeysLooselyMatch(string a, string b)
    {
        if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
        if (a.Length >= 2 && b.Length >= 2
            && (a.EndsWith(b, StringComparison.OrdinalIgnoreCase)
                || b.EndsWith(a, StringComparison.OrdinalIgnoreCase)))
            return true;
        return false;
    }

    private static Dictionary<string, QuantFact> ToMap(IEnumerable<QuantFact> facts)
    {
        var map = new Dictionary<string, QuantFact>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in facts)
            if (!map.ContainsKey(f.Key))
                map[f.Key] = f;
        return map;
    }

    private static List<string> ExtractStructuredBlocks(string evidence)
    {
        var blocks = new List<string>();
        var matches = StructuredHeadingRegex().Matches(evidence).Cast<Match>().ToList();
        for (var i = 0; i < matches.Count; i++)
        {
            var start = matches[i].Index;
            var end = i + 1 < matches.Count ? matches[i + 1].Index : Math.Min(evidence.Length, start + 900);
            var body = evidence[start..end].Trim();
            // 截到下一中文小节标题
            var cut = Regex.Match(body, @"\n\s*[一二三四五六七八九十\d]+[、．.][^\n]{0,40}");
            if (cut.Success && cut.Index > 20)
                body = body[..cut.Index].Trim();
            if (ExtractFacts(body).Count >= 3)
                blocks.Add(body);
        }

        if (blocks.Count == 0)
        {
            // 无显式标题：取事实密度最高的连续窗口
            var dense = FindDenseFactWindow(evidence);
            if (!string.IsNullOrWhiteSpace(dense))
                blocks.Add(dense);
        }

        return blocks;
    }

    private static string? FindDenseFactWindow(string evidence)
    {
        var lines = evidence.Replace("\r\n", "\n").Split('\n');
        var bestStart = -1;
        var bestEnd = -1;
        var bestCount = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            var count = 0;
            var j = i;
            var sbLen = 0;
            for (; j < lines.Length && j < i + 12; j++)
            {
                var c = ExtractFacts(lines[j]).Count;
                if (c == 0 && count > 0 && string.IsNullOrWhiteSpace(lines[j])) continue;
                if (c == 0 && count > 0) break;
                count += c;
                sbLen += lines[j].Length;
                if (sbLen > 800) break;
            }

            if (count > bestCount)
            {
                bestCount = count;
                bestStart = i;
                bestEnd = j;
            }
        }

        if (bestCount < 5 || bestStart < 0) return null;
        return string.Join("\n", lines[bestStart..bestEnd]).Trim();
    }

    private static int CountFactsIn(string block) => ExtractFacts(block).Count;

    private static string FormatFact(QuantFact f) => $"{TrimNum(f.Number)}{f.Unit}";

    private static string TrimNum(double n) =>
        Math.Abs(n % 1) < 0.0001 ? ((int)n).ToString() : n.ToString("0.##");

    private static bool SameUnit(string a, string b) =>
        string.Equals(NormalizeUnit(a), NormalizeUnit(b), StringComparison.OrdinalIgnoreCase);

    private static string NormalizeUnit(string u) => u switch
    {
        "克" => "g",
        "％" => "%",
        "升" => "L",
        "h" => "小时",
        "min" => "分钟",
        "s" => "秒",
        _ => u
    };

    private static string NormalizeKey(string key)
    {
        key = key.Trim().TrimEnd('：', ':', '=', '（', '(');
        foreach (var p in new[] { "用", "取", "加", "另", "各", "约", "共", "计" })
            if (key.StartsWith(p, StringComparison.Ordinal) && key.Length - p.Length >= 2)
                key = key[p.Length..];
        return key;
    }

    private static bool IsNoiseKey(string key)
    {
        if (key.Length > 20) return true;
        return key is "辨证" or "治法" or "方药" or "内服" or "外用" or "注意事项"
            or "饮食" or "保湿" or "剂量" or "以上" or "如下" or "参见" or "见图"
            or "大约" or "共计" or "合计" or "数量" or "单位" or "参数" or "规格"
            or "step" or "item" or "value" or "total" or "about";
    }

    private static bool LooksLikeInventedGlosses(string answer, IEnumerable<string> keys)
    {
        var glossHits = 0;
        foreach (var h in keys.Take(16))
        {
            var idx = answer.IndexOf(h, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) continue;
            var window = answer.Substring(idx, Math.Min(100, answer.Length - idx));
            if (!window.Contains('：') && !window.Contains(':')) continue;
            var after = window.Split(new[] { '：', ':' }, 2);
            if (after.Length != 2) continue;
            var gloss = after[1].Trim();
            // 数值单位后的长中文解说，且不像继续列下一项
            if (gloss.Length >= 8
                && gloss.Count(c => c is >= '\u4e00' and <= '\u9fff') >= 4
                && !QuantFactRegex().IsMatch(gloss[..Math.Min(24, gloss.Length)]))
                glossHits++;
        }

        return glossHits >= 3;
    }

    private static string StripUnreliableStructuredSections(string answer)
    {
        var lines = answer.Replace("\r\n", "\n").Split('\n');
        var sb = new StringBuilder();
        var skipping = false;
        foreach (var line in lines)
        {
            var t = line.Trim();
            if (StructuredHeadingRegex().IsMatch(t)
                || Regex.IsMatch(t, @"^(#{1,3}\s*)?(方药组合|参数列表|配置清单|材料明细)"))
            {
                skipping = true;
                continue;
            }

            if (skipping)
            {
                if (Regex.IsMatch(t, @"^(#{1,3}\s*)?(辨证|治法|总结|结论|引用|溯源|背景|概述|注意|风险|适用)"))
                    skipping = false;
                else if (t.Length == 0)
                    continue;
                else if (QuantFactRegex().IsMatch(t) || Regex.IsMatch(t, @"^[-*•、\d]+"))
                    continue;
                else if (t.StartsWith('（') || t.StartsWith('('))
                    continue;
                else
                    skipping = false;
            }

            if (!skipping)
                sb.AppendLine(line);
        }

        return sb.ToString().Trim();
    }
}

/// <summary>旧名兼容，转发到 <see cref="KnowledgeEvidenceFidelity"/>。</summary>
public static class KnowledgeFormulaFidelity
{
    public static bool EvidenceHasFormula(IEnumerable<string> evidenceTexts) =>
        KnowledgeEvidenceFidelity.EvidenceHasStructuredFacts(evidenceTexts);

    public static KnowledgeEvidenceFidelity.FidelityResult Enforce(string answer, IReadOnlyList<string> evidenceTexts) =>
        KnowledgeEvidenceFidelity.Enforce(answer, evidenceTexts);
}
