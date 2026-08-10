using CyberTranslator.Business.Knowledge.Services.Parsers;
using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Business.Knowledge.Abstractions;
using System.Text;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Core.Media;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Business.Knowledge.Services;

public sealed class KnowledgeModalityRouter : IKnowledgeModalityRouter
{
    private static readonly HashSet<string> ImageExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp", ".tif", ".tiff"
    };

    private static readonly HashSet<string> AudioExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".wav", ".m4a", ".aac", ".flac", ".ogg", ".wma", ".opus"
    };

    private static readonly HashSet<string> VideoExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mkv", ".webm", ".mov", ".avi", ".wmv", ".m4v", ".mpeg", ".mpg"
    };

    private readonly DocumentParserRegistry _parsers;
    private readonly ILayoutOcrClient _ocr;
    private readonly IWhisperTranscriptionClient _whisper;
    private readonly MediaDocumentParser _mediaParser;
    private readonly IDocumentImageExtractor _imageExtractor;
    private readonly KnowledgeOptions _options;
    private readonly ILogger<KnowledgeModalityRouter> _logger;

    public KnowledgeModalityRouter(
        DocumentParserRegistry parsers,
        ILayoutOcrClient ocr,
        IWhisperTranscriptionClient whisper,
        MediaDocumentParser mediaParser,
        IDocumentImageExtractor imageExtractor,
        IOptions<KnowledgeOptions> options,
        ILogger<KnowledgeModalityRouter> logger)
    {
        _parsers = parsers;
        _ocr = ocr;
        _whisper = whisper;
        _mediaParser = mediaParser;
        _imageExtractor = imageExtractor;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<ParsedAssetTree> BuildTreeAsync(
        string storagePath,
        string fileName,
        string? mimeType,
        string workDir,
        CancellationToken ct)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        Directory.CreateDirectory(workDir);

        if (ImageExts.Contains(ext) || (mimeType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ?? false))
            return await BuildFromImageAsync(storagePath, fileName, workDir, ct);

        if (AudioExts.Contains(ext) || VideoExts.Contains(ext)
            || (mimeType?.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) ?? false)
            || (mimeType?.StartsWith("video/", StringComparison.OrdinalIgnoreCase) ?? false))
            return await BuildFromMediaAsync(storagePath, fileName, ext, ct);

        // PDF / Office / text：先试 native；空文本或扫描件走 OCR
        ParsedDocument? native = null;
        Exception? nativeError = null;
        try
        {
            await using var stream = File.OpenRead(storagePath);
            var parser = _parsers.Resolve(fileName, mimeType);
            native = await parser.ParseAsync(stream, fileName, ct);
        }
        catch (Exception ex)
        {
            nativeError = ex;
            _logger.LogInformation(ex, "Native parse failed for {File}; will try OCR if enabled.", fileName);
        }

        var needsOcr = native is null
                       || string.IsNullOrWhiteSpace(native.Text)
                       || native.Text.Trim().Length < 20
                       || (ext == ".pdf" && (native.Sections is null || native.Sections.Count == 0));

        if (needsOcr && _ocr.IsEnabled)
        {
            var ocr = await _ocr.ParseAsync(storagePath, fileName, ct);
            if (ocr is not null)
                return FromOcrResult(ocr);
        }

        if (native is null)
        {
            if (_options.AliyunOcr.FallbackNative == false || nativeError is not null)
            {
                throw nativeError ?? new InvalidOperationException(
                    "无法解析文件。扫描件请启用 Knowledge:LocalOcr（Ollama qwen2.5vl）或配置 Knowledge:AliyunOcr。");
            }

            throw new InvalidOperationException(
                nativeError?.Message ?? "无法解析文件。");
        }

        if (string.IsNullOrWhiteSpace(native.Text) || native.Text.Trim().Length < 20)
        {
            throw new InvalidOperationException(
                "未能提取到有效文本（可能是扫描件/纯图片）。请启用 Knowledge:LocalOcr（qwen2.5vl）或 Knowledge:AliyunOcr 后重试，或上传可复制文本文件。");
        }

        IReadOnlyList<ExtractedDocImage> images = Array.Empty<ExtractedDocImage>();
        if (_options.ImageCaption.Enabled)
        {
            images = await _imageExtractor.ExtractAsync(
                storagePath, fileName, workDir, _options.ImageCaption, ct);
        }

        return FromNativeDocument(native, "native", "text", images);
    }

    private static ParsedAssetTree FromNativeDocument(
        ParsedDocument doc,
        string engine,
        string primaryModality,
        IReadOnlyList<ExtractedDocImage>? images = null)
    {
        var tree = new ParsedAssetTree
        {
            Title = doc.Title,
            LanguageHint = doc.LanguageHint,
            FullText = doc.Text,
            ParseEngine = engine,
            PrimaryModality = primaryModality
        };

        if (doc.Sections is { Count: > 0 })
        {
            foreach (var (anchor, section) in doc.Sections)
            {
                int? page = null;
                if (anchor.StartsWith("p", StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(anchor[1..], out var p))
                    page = p;

                var heading = page is int pg ? $"第{pg}页" : anchor;
                var unit = new ParsedAssetUnit
                {
                    Kind = page is null ? "section" : "page",
                    HeadingPath = heading,
                    Page = page,
                    Anchor = anchor,
                    ParentContent = section
                };

                foreach (var para in SplitParagraphs(section))
                {
                    unit.Blocks.Add(new ParsedAssetBlock
                    {
                        Modality = "text",
                        Content = para
                    });
                }

                if (unit.Blocks.Count == 0 && !string.IsNullOrWhiteSpace(section))
                {
                    unit.Blocks.Add(new ParsedAssetBlock { Modality = "text", Content = section });
                }

                if (images is { Count: > 0 } && page is int pageNo)
                {
                    foreach (var img in images.Where(i => i.Page == pageNo))
                    {
                        unit.Blocks.Add(new ParsedAssetBlock
                        {
                            Modality = "image",
                            Content = string.Empty,
                            AssetPath = img.RelativePath,
                            CaptionHint = "示例图片"
                        });
                    }
                }

                tree.Units.Add(unit);
            }
        }
        else
        {
            var unit = new ParsedAssetUnit
            {
                Kind = "document",
                HeadingPath = doc.Title,
                ParentContent = doc.Text
            };
            foreach (var para in SplitParagraphs(doc.Text))
                unit.Blocks.Add(new ParsedAssetBlock { Modality = "text", Content = para });
            if (unit.Blocks.Count == 0)
                unit.Blocks.Add(new ParsedAssetBlock { Modality = "text", Content = doc.Text });
            tree.Units.Add(unit);
        }

        AttachUnplacedImages(tree, images);
        return tree;
    }

    /// <summary>DOCX/PPTX 或未匹配到页的图片：挂到对应幻灯片或文档末尾专用单元。</summary>
    private static void AttachUnplacedImages(ParsedAssetTree tree, IReadOnlyList<ExtractedDocImage>? images)
    {
        if (images is null || images.Count == 0) return;

        var placed = tree.Units
            .SelectMany(u => u.Blocks)
            .Where(b => !string.IsNullOrWhiteSpace(b.AssetPath))
            .Select(b => b.AssetPath!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var img in images)
        {
            if (placed.Contains(img.RelativePath)) continue;

            ParsedAssetUnit? unit = null;
            if (img.Slide is int slide)
            {
                unit = tree.Units.FirstOrDefault(u =>
                    u.Slide == slide
                    || (u.HeadingPath?.Contains($"幻灯片 {slide}", StringComparison.Ordinal) ?? false)
                    || (u.Anchor?.Equals($"s{slide}", StringComparison.OrdinalIgnoreCase) ?? false));
            }

            if (unit is null && img.Page is int page)
            {
                unit = tree.Units.FirstOrDefault(u => u.Page == page);
            }

            if (unit is null)
            {
                unit = new ParsedAssetUnit
                {
                    Kind = img.Slide is not null ? "slide" : "section",
                    HeadingPath = img.Slide is int s ? $"幻灯片 {s} · 示例图片" : "示例图片",
                    Page = img.Page,
                    Slide = img.Slide,
                    ParentContent = img.NearbyText ?? "示例图片",
                    Anchor = img.Slide is int ss ? $"s{ss}" : img.Page is int pp ? $"p{pp}" : "images"
                };
                tree.Units.Add(unit);
            }

            unit.Blocks.Add(new ParsedAssetBlock
            {
                Modality = "image",
                Content = string.Empty,
                AssetPath = img.RelativePath,
                CaptionHint = string.IsNullOrWhiteSpace(img.NearbyText) ? "示例图片" : TruncateHint(img.NearbyText!, 80)
            });
        }
    }

    private static string TruncateHint(string text, int max)
        => text.Length <= max ? text : text[..max] + "…";

    private static ParsedAssetTree FromOcrResult(LayoutOcrResult ocr)
    {
        var tree = new ParsedAssetTree
        {
            Title = ocr.Title,
            FullText = ocr.Markdown,
            ParseEngine = ocr.Engine,
            PrimaryModality = "ocr"
        };

        var byPage = ocr.Blocks
            .GroupBy(b => b.Page ?? 0)
            .OrderBy(g => g.Key);

        var any = false;
        foreach (var group in byPage)
        {
            any = true;
            var page = group.Key == 0 ? (int?)null : group.Key;
            var heading = group.Select(b => b.HeadingPath).FirstOrDefault(h => !string.IsNullOrWhiteSpace(h))
                          ?? (page is int p ? $"第{p}页" : ocr.Title);
            var parentSb = new StringBuilder();
            var unit = new ParsedAssetUnit
            {
                Kind = page is null ? "section" : "page",
                HeadingPath = heading!,
                Page = page,
                Anchor = page is int pg ? $"p{pg}" : null
            };

            foreach (var block in group)
            {
                parentSb.AppendLine(block.Content);
                var modality = block.Kind.Equals("image", StringComparison.OrdinalIgnoreCase)
                               || block.Kind.Equals("ocr", StringComparison.OrdinalIgnoreCase)
                    ? (string.IsNullOrWhiteSpace(block.AssetPath) ? "ocr" : "image")
                    : "text";
                unit.Blocks.Add(new ParsedAssetBlock
                {
                    Modality = modality,
                    Content = block.Content,
                    AssetPath = block.AssetPath,
                    BBoxJson = block.BBoxJson,
                    CaptionHint = modality is "image" or "ocr" ? "示例图片" : null
                });
            }

            unit.ParentContent = parentSb.ToString().Trim();
            tree.Units.Add(unit);
        }

        if (!any)
        {
            var unit = new ParsedAssetUnit
            {
                Kind = "document",
                HeadingPath = ocr.Title,
                ParentContent = ocr.Markdown
            };
            foreach (var para in SplitParagraphs(ocr.Markdown))
                unit.Blocks.Add(new ParsedAssetBlock { Modality = "ocr", Content = para });
            tree.Units.Add(unit);
        }

        return tree;
    }

    private async Task<ParsedAssetTree> BuildFromImageAsync(
        string storagePath, string fileName, string workDir, CancellationToken ct)
    {
        var title = Path.GetFileNameWithoutExtension(fileName);
        var assetRel = "assets/" + Path.GetFileName(fileName);
        var assetDir = Path.Combine(workDir, "assets");
        Directory.CreateDirectory(assetDir);
        var assetAbs = Path.Combine(assetDir, Path.GetFileName(fileName));
        File.Copy(storagePath, assetAbs, overwrite: true);

        string content = $"图片资料：{title}";
        string engine = "image_native";

        if (_ocr.IsEnabled)
        {
            var ocr = await _ocr.ParseAsync(storagePath, fileName, ct);
            if (ocr is not null && !string.IsNullOrWhiteSpace(ocr.Markdown))
            {
                content = ocr.Markdown;
                engine = ocr.Engine;
                return FromOcrResult(ocr with { Title = string.IsNullOrWhiteSpace(ocr.Title) ? title : ocr.Title });
            }
        }

        var tree = new ParsedAssetTree
        {
            Title = title,
            FullText = content,
            ParseEngine = engine,
            PrimaryModality = "image"
        };
        var unit = new ParsedAssetUnit
        {
            Kind = "document",
            HeadingPath = title,
            Page = 1,
            ParentContent = content,
            Anchor = "p1"
        };
        unit.Blocks.Add(new ParsedAssetBlock
        {
            Modality = "image",
            Content = content,
            AssetPath = assetRel,
            CaptionHint = "示例图片"
        });
        tree.Units.Add(unit);
        return tree;
    }

    private async Task<ParsedAssetTree> BuildFromMediaAsync(
        string storagePath, string fileName, string ext, CancellationToken ct)
    {
        var title = Path.GetFileNameWithoutExtension(fileName);
        var isVideo = VideoExts.Contains(ext);
        var primary = isVideo ? "video" : "audio";
        var tree = new ParsedAssetTree
        {
            Title = title,
            ParseEngine = "whisper",
            PrimaryModality = primary
        };

        IReadOnlyList<WhisperSegment> segments = [];
        if (_options.EnableMediaTranscription && _whisper.IsConfigured)
        {
            try
            {
                var audioPath = storagePath;
                var work = Path.Combine(Path.GetTempPath(), "knowledge-asr-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(work);
                try
                {
                    if (isVideo)
                    {
                        var extracted = Path.Combine(work, "audio.wav");
                        if (await _mediaParser.ExtractAudioAsync(storagePath, extracted, ct))
                            audioPath = extracted;
                    }

                    segments = await _whisper.TranscribeAsync(audioPath, ct);
                }
                finally
                {
                    try { Directory.Delete(work, true); } catch { /* ignore */ }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Whisper failed for {File}", fileName);
            }
        }

        if (segments.Count == 0)
        {
            // 回退 MediaDocumentParser 元数据文本
            await using var stream = File.OpenRead(storagePath);
            var parser = _parsers.Resolve(fileName, null);
            var parsed = await parser.ParseAsync(stream, fileName, ct);
            tree.FullText = parsed.Text;
            tree.ParseEngine = "media_metadata";
            var unit = new ParsedAssetUnit
            {
                Kind = "document",
                HeadingPath = title,
                ParentContent = parsed.Text
            };
            unit.Blocks.Add(new ParsedAssetBlock
            {
                Modality = primary,
                Content = parsed.Text,
                CaptionHint = isVideo ? "视频元数据" : "音频元数据"
            });
            tree.Units.Add(unit);
            return tree;
        }

        const int windowMs = 180_000;
        var fullSb = new StringBuilder();
        var buckets = new Dictionary<int, List<WhisperSegment>>();
        foreach (var seg in segments)
        {
            var startMs = (int)(seg.StartSeconds * 1000);
            var endMs = (int)(seg.EndSeconds * 1000);
            var bucket = startMs / windowMs;
            if (!buckets.TryGetValue(bucket, out var list))
            {
                list = [];
                buckets[bucket] = list;
            }

            list.Add(seg);
            fullSb.AppendLine($"[{ParentChildChunkBuilder.FormatMs(startMs)}-{ParentChildChunkBuilder.FormatMs(endMs)}] {seg.Text}");
        }

        tree.FullText = fullSb.ToString().Trim();

        foreach (var bucket in buckets.OrderBy(kv => kv.Key))
        {
            var segs = bucket.Value;
            var startMs = (int)(segs.Min(s => s.StartSeconds) * 1000);
            var endMs = (int)(segs.Max(s => s.EndSeconds) * 1000);
            var parentSb = new StringBuilder();
            var unit = new ParsedAssetUnit
            {
                Kind = "time_window",
                HeadingPath = $"{title} · {ParentChildChunkBuilder.FormatMs(startMs)}–{ParentChildChunkBuilder.FormatMs(endMs)}",
                StartMs = startMs,
                EndMs = endMs,
                Anchor = $"t{startMs}-{endMs}"
            };

            foreach (var seg in segs)
            {
                var sMs = (int)(seg.StartSeconds * 1000);
                var eMs = (int)(seg.EndSeconds * 1000);
                parentSb.AppendLine(seg.Text);
                unit.Blocks.Add(new ParsedAssetBlock
                {
                    Modality = "transcript",
                    Content = seg.Text.Trim(),
                    StartMs = sMs,
                    EndMs = eMs,
                    CaptionHint = "转写片段"
                });
            }

            unit.ParentContent = parentSb.ToString().Trim();
            tree.Units.Add(unit);
        }

        return tree;
    }

    private static IEnumerable<string> SplitParagraphs(string text)
    {
        text = text.Replace("\r\n", "\n").Trim();
        if (string.IsNullOrWhiteSpace(text)) yield break;

        var parts = text.Split(["\n\n", "\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var buffer = new StringBuilder();
        foreach (var part in parts)
        {
            if (part.Length >= 80)
            {
                if (buffer.Length > 0)
                {
                    yield return buffer.ToString().Trim();
                    buffer.Clear();
                }

                yield return part;
            }
            else
            {
                if (buffer.Length > 0) buffer.AppendLine();
                buffer.Append(part);
                if (buffer.Length >= 400)
                {
                    yield return buffer.ToString().Trim();
                    buffer.Clear();
                }
            }
        }

        if (buffer.Length > 0)
            yield return buffer.ToString().Trim();
    }
}
