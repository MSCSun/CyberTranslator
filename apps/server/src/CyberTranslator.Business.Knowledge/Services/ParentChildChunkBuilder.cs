using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Abstractions;
using System.Text;

namespace CyberTranslator.Business.Knowledge.Services;

public static class ParentChildChunkBuilder
{
    public static IReadOnlyList<BuiltKnowledgeChunk> Build(
        ParsedAssetTree tree,
        int childSizeChars,
        int childOverlapChars,
        int mediaParentWindowMs = 180_000)
    {
        var result = new List<BuiltKnowledgeChunk>();
        var index = 0;

        if (tree.Units.Count == 0)
        {
            // 兜底：整篇文本按窗口切，仍建一层 parent
            var parentId = Guid.NewGuid();
            var parentContent = tree.FullText;
            result.Add(new BuiltKnowledgeChunk
            {
                Id = parentId,
                ChunkIndex = index++,
                ChunkRole = "parent",
                Content = parentContent,
                Summary = Truncate(parentContent, 80),
                Modality = tree.PrimaryModality,
                Lane = "textified",
                HeadingPath = tree.Title,
                ProvenanceLabel = BuildLabel(tree.Title, null, null, null, null, "全文")
            });

            string? activeSection = null;
            foreach (var piece in SplitWindow(parentContent, childSizeChars, childOverlapChars))
            {
                if (KnowledgeSectionHelper.ExtractLastSectionTitle(piece) is { } found)
                    activeSection = found;
                var bound = KnowledgeSectionHelper.PrefixSection(piece, activeSection);
                var heading = KnowledgeSectionHelper.MergeHeadingPath(tree.Title, activeSection);
                result.Add(new BuiltKnowledgeChunk
                {
                    Id = Guid.NewGuid(),
                    ParentChunkId = parentId,
                    ChunkIndex = index++,
                    ChunkRole = "child",
                    Content = bound,
                    Summary = Truncate(bound, 80),
                    Modality = "text",
                    Lane = "textified",
                    HeadingPath = heading,
                    ProvenanceLabel = BuildLabel(tree.Title, heading, null, null, null, "段落")
                });
            }

            return result;
        }

        foreach (var unit in tree.Units)
        {
            var parentId = Guid.NewGuid();
            var parentText = string.IsNullOrWhiteSpace(unit.ParentContent)
                ? string.Join("\n", unit.Blocks.Select(b => b.Content).Where(c => !string.IsNullOrWhiteSpace(c)))
                : unit.ParentContent;

            result.Add(new BuiltKnowledgeChunk
            {
                Id = parentId,
                ChunkIndex = index++,
                ChunkRole = "parent",
                Content = parentText,
                Summary = Truncate(parentText, 80),
                Anchor = unit.Anchor,
                Modality = InferUnitModality(unit),
                Lane = "textified",
                HeadingPath = unit.HeadingPath,
                Page = unit.Page,
                Slide = unit.Slide,
                StartMs = unit.StartMs,
                EndMs = unit.EndMs,
                ProvenanceLabel = BuildLabel(
                    tree.Title, unit.HeadingPath, unit.Page, unit.StartMs, unit.EndMs, UnitKindLabel(unit.Kind))
            });

            var activeSection = KnowledgeSectionHelper.ExtractLastSectionTitle(unit.HeadingPath)
                                ?? KnowledgeSectionHelper.ExtractLastSectionTitle(parentText);

            if (unit.Blocks.Count == 0)
            {
                foreach (var piece in SplitWindow(parentText, childSizeChars, childOverlapChars))
                {
                    var sec = KnowledgeSectionHelper.ExtractLastSectionTitle(piece) ?? activeSection;
                    if (KnowledgeSectionHelper.ExtractLastSectionTitle(piece) is { } found)
                        activeSection = found;
                    var bound = BindContext(piece, unit, sec);
                    result.Add(MakeChild(
                        parentId, ref index, bound, "text", unit, tree.Title, null, null, "textified", "段落",
                        sectionTitle: sec));
                }
                continue;
            }

            foreach (var block in unit.Blocks)
            {
                if (string.IsNullOrWhiteSpace(block.Content) && string.IsNullOrWhiteSpace(block.AssetPath))
                    continue;

                var modality = block.Modality;
                var lane = NeedsMultimodal(modality) ? "both" : "textified";
                var kindLabel = modality switch
                {
                    "image" => "示例图片",
                    "ocr" => string.IsNullOrWhiteSpace(block.AssetPath) ? "OCR" : "示例图片",
                    "transcript" => "转写片段",
                    "audio" => "音频",
                    "video" => "视频帧",
                    _ => string.IsNullOrWhiteSpace(block.CaptionHint) ? "段落" : block.CaptionHint!
                };

                // 旧 CaptionHint「插图」统一为「示例图片」
                if (kindLabel is "插图" or "插图/OCR")
                    kindLabel = "示例图片";

                var text = block.Content;
                if (string.IsNullOrWhiteSpace(text) && !string.IsNullOrWhiteSpace(block.CaptionHint))
                    text = block.CaptionHint!;

                if (KnowledgeSectionHelper.ExtractLastSectionTitle(text) is { } blockSec)
                    activeSection = blockSec;

                // 图注/转写：整块作为单个 child，不与其它段落混窗
                if (modality is "image" or "ocr" or "transcript" or "audio" or "video"
                    || text.Length <= childSizeChars)
                {
                    var boundContent = BindContext(text, unit, activeSection);
                    result.Add(MakeChild(
                        parentId, ref index, boundContent, modality, unit, tree.Title,
                        block.AssetPath, block.BBoxJson, lane, kindLabel,
                        block.StartMs ?? unit.StartMs, block.EndMs ?? unit.EndMs,
                        sectionTitle: activeSection));
                }
                else
                {
                    foreach (var piece in SplitWindow(text, childSizeChars, childOverlapChars))
                    {
                        if (KnowledgeSectionHelper.ExtractLastSectionTitle(piece) is { } pieceSec)
                            activeSection = pieceSec;
                        var bound = BindContext(piece, unit, activeSection);
                        result.Add(MakeChild(
                            parentId, ref index, bound, modality, unit, tree.Title,
                            block.AssetPath, block.BBoxJson, lane, kindLabel,
                            block.StartMs ?? unit.StartMs, block.EndMs ?? unit.EndMs,
                            sectionTitle: activeSection));
                    }
                }
            }
        }

        _ = mediaParentWindowMs;
        return result;
    }

    private static BuiltKnowledgeChunk MakeChild(
        Guid parentId,
        ref int index,
        string content,
        string modality,
        ParsedAssetUnit unit,
        string docTitle,
        string? assetPath,
        string? bbox,
        string lane,
        string kindLabel,
        int? startMs = null,
        int? endMs = null,
        string? sectionTitle = null)
    {
        var sm = startMs ?? unit.StartMs;
        var em = endMs ?? unit.EndMs;
        var heading = KnowledgeSectionHelper.MergeHeadingPath(unit.HeadingPath, sectionTitle);
        return new BuiltKnowledgeChunk
        {
            Id = Guid.NewGuid(),
            ParentChunkId = parentId,
            ChunkIndex = index++,
            ChunkRole = "child",
            Content = content,
            Summary = Truncate(content, 80),
            Anchor = unit.Anchor,
            Modality = modality,
            Lane = lane,
            HeadingPath = heading,
            Page = unit.Page,
            Slide = unit.Slide,
            StartMs = sm,
            EndMs = em,
            AssetPath = assetPath,
            BBoxJson = bbox,
            ProvenanceLabel = BuildLabel(docTitle, heading, unit.Page, sm, em, kindLabel)
        };
    }

    private static string BindContext(string content, ParsedAssetUnit unit, string? sectionTitle = null)
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(unit.HeadingPath))
            sb.AppendLine($"【章节】{unit.HeadingPath}");
        if (unit.Page is int p)
            sb.AppendLine($"【页码】第 {p} 页");
        if (unit.StartMs is int s && unit.EndMs is int e)
            sb.AppendLine($"【时间】{FormatMs(s)} – {FormatMs(e)}");
        var body = KnowledgeSectionHelper.PrefixSection(content.Trim(), sectionTitle);
        sb.AppendLine(body);
        return sb.ToString().Trim();
    }

    public static string BuildLabel(
        string? title,
        string? heading,
        int? page,
        int? startMs,
        int? endMs,
        string kind)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(title))
            parts.Add($"《{title.Trim()}》");
        if (!string.IsNullOrWhiteSpace(heading))
            parts.Add(heading.Trim());
        if (page is int p)
            parts.Add($"第{p}页");
        if (startMs is int s)
        {
            var end = endMs is int e ? FormatMs(e) : null;
            parts.Add(end is null ? FormatMs(s) : $"{FormatMs(s)}–{end}");
        }
        parts.Add(kind);
        return string.Join(" · ", parts);
    }

    public static string FormatMs(int ms)
    {
        var ts = TimeSpan.FromMilliseconds(Math.Max(0, ms));
        if (ts.TotalHours >= 1)
            return $"{(int)ts.TotalHours}:{ts.Minutes:D2}:{ts.Seconds:D2}";
        return $"{ts.Minutes}:{ts.Seconds:D2}";
    }

    private static string InferUnitModality(ParsedAssetUnit unit)
    {
        if (unit.Blocks.Any(b => b.Modality is "transcript" or "audio" or "video"))
            return unit.Blocks.Any(b => b.Modality == "video") ? "video" : "audio";
        if (unit.Blocks.Any(b => b.Modality is "image" or "ocr"))
            return "image";
        return "text";
    }

    private static bool NeedsMultimodal(string modality) =>
        modality is "image" or "ocr" or "audio" or "video";

    private static string UnitKindLabel(string kind) => kind switch
    {
        "page" => "页面",
        "time_window" => "时段",
        "document" => "文档",
        _ => "章节"
    };

    private static string Truncate(string text, int max)
    {
        text = text.Trim();
        if (text.Length <= max) return text;
        return text[..max] + "…";
    }

    private static IEnumerable<string> SplitWindow(string text, int chunkSize, int overlap)
    {
        text = text.Replace("\r\n", "\n").Trim();
        if (text.Length == 0) yield break;
        if (text.Length <= chunkSize)
        {
            yield return text;
            yield break;
        }

        overlap = Math.Clamp(overlap, 0, chunkSize / 2);
        var start = 0;
        while (start < text.Length)
        {
            var end = Math.Min(start + chunkSize, text.Length);
            if (end < text.Length)
            {
                var lookBack = Math.Min(120, end - start);
                var soft = text.LastIndexOfAny(['\n', '。', '！', '？', '.', '!', '?'], end - 1, lookBack);
                if (soft > start + chunkSize / 3)
                    end = soft + 1;
            }

            var piece = text[start..end].Trim();
            if (!string.IsNullOrWhiteSpace(piece))
                yield return piece;

            if (end >= text.Length) yield break;
            var next = end - overlap;
            start = next <= start ? end : next;
        }
    }
}
