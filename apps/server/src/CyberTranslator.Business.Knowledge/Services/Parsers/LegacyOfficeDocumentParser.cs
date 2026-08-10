using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Business.Knowledge.Services.Parsers;

/// <summary>
/// 旧版 Office（.doc/.xls/.ppt）与扩展名错标：
/// - 若实际是 OOXML ZIP，按内容类型转交 docx/xlsx/pptx 解析器
/// - 若配置了 LibreOffice，先转为对应 OOXML 再解析
/// - RTF 直接抽文本
/// </summary>
public sealed class LegacyOfficeDocumentParser : IDocumentParser
{
    private readonly KnowledgeOptions _options;
    private readonly DocxDocumentParser _docx = new();
    private readonly XlsxDocumentParser _xlsx = new();
    private readonly PptxDocumentParser _pptx = new();
    private readonly ILogger<LegacyOfficeDocumentParser> _logger;

    public LegacyOfficeDocumentParser(
        IOptions<KnowledgeOptions> options,
        ILogger<LegacyOfficeDocumentParser> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public bool CanParse(string fileName, string? mimeType)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext is ".doc" or ".xls" or ".ppt" or ".rtf"
               || string.Equals(mimeType, "application/msword", StringComparison.OrdinalIgnoreCase)
               || string.Equals(mimeType, "application/vnd.ms-excel", StringComparison.OrdinalIgnoreCase)
               || string.Equals(mimeType, "application/vnd.ms-powerpoint", StringComparison.OrdinalIgnoreCase)
               || string.Equals(mimeType, "application/rtf", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<ParsedDocument> ParseAsync(Stream stream, string fileName, CancellationToken ct)
    {
        using var ms = OpenXmlHelpers.Buffer(stream);
        var ext = Path.GetExtension(fileName).ToLowerInvariant();

        // RTF
        ms.Position = 0;
        var head = new byte[16];
        var n = ms.Read(head, 0, head.Length);
        ms.Position = 0;
        var headText = Encoding.ASCII.GetString(head, 0, n);
        if (ext == ".rtf" || headText.StartsWith(@"{\rtf", StringComparison.Ordinal))
            return ParseRtf(ms, fileName);

        // 实际是 OOXML（很多文件扩展名仍是 .doc）
        if (OpenXmlHelpers.LooksLikeZip(ms))
        {
            ms.Position = 0;
            var kind = DetectOoxmlKind(ms);
            ms.Position = 0;
            return kind switch
            {
                "xlsx" => await _xlsx.ParseAsync(ms, Path.ChangeExtension(fileName, ".xlsx"), ct),
                "pptx" => await _pptx.ParseAsync(ms, Path.ChangeExtension(fileName, ".pptx"), ct),
                _ => await _docx.ParseAsync(ms, Path.ChangeExtension(fileName, ".docx"), ct)
            };
        }

            // LibreOffice 转换
        var soffice = ResolveLibreOffice();
        if (!string.IsNullOrWhiteSpace(soffice))
        {
            ms.Position = 0;
            var converted = await ConvertWithLibreOfficeAsync(ms, fileName, soffice, ct);
            if (converted is not null)
                return converted;
        }

        throw new InvalidOperationException(
            $"无法直接解析旧版 Office 文件（{ext}）。请用 Word/WPS 另存为 .docx/.xlsx/.pptx 后上传；" +
            "或在 Knowledge:LibreOfficePath 配置 LibreOffice 以自动转换。");
    }

    private static ParsedDocument ParseRtf(MemoryStream ms, string fileName)
    {
        ms.Position = 0;
        using var reader = new StreamReader(ms, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var rtf = reader.ReadToEnd();
        var text = StripRtf(rtf);
        text = OpenXmlHelpers.Normalize(text);
        if (string.IsNullOrWhiteSpace(text))
            throw new InvalidOperationException("RTF 未提取到文本。");
        return new ParsedDocument(Path.GetFileNameWithoutExtension(fileName), text, null);
    }

    private static string StripRtf(string rtf)
    {
        var sb = new StringBuilder(rtf.Length);
        var i = 0;
        while (i < rtf.Length)
        {
            var c = rtf[i];
            if (c == '\\')
            {
                i++;
                if (i >= rtf.Length) break;
                if (rtf[i] is '{' or '}' or '\\')
                {
                    sb.Append(rtf[i]);
                    i++;
                    continue;
                }

                if (rtf[i] == '\'')
                {
                    // hex char \'hh
                    if (i + 2 < rtf.Length &&
                        int.TryParse(rtf.AsSpan(i + 1, 2), System.Globalization.NumberStyles.HexNumber, null, out var code))
                    {
                        try
                        {
                            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                            sb.Append(Encoding.GetEncoding(1252).GetString([(byte)code]));
                        }
                        catch
                        {
                            sb.Append((char)code);
                        }

                        i += 3;
                        continue;
                    }
                }

                // control word
                while (i < rtf.Length && char.IsLetter(rtf[i])) i++;
                if (i < rtf.Length && (rtf[i] == '-' || char.IsDigit(rtf[i])))
                {
                    if (rtf[i] == '-') i++;
                    while (i < rtf.Length && char.IsDigit(rtf[i])) i++;
                }

                if (i < rtf.Length && rtf[i] == ' ') i++;
                continue;
            }

            if (c is '{' or '}')
            {
                i++;
                continue;
            }

            if (c == '\r' || c == '\n')
            {
                sb.Append('\n');
                i++;
                continue;
            }

            sb.Append(c);
            i++;
        }

        return sb.ToString();
    }

    private static string DetectOoxmlKind(Stream zipStream)
    {
        var pos = zipStream.Position;
        try
        {
            using var zip = new ZipArchive(zipStream, ZipArchiveMode.Read, leaveOpen: true);
            var entry = zip.GetEntry("[Content_Types].xml");
            if (entry is null) return "docx";
            using var s = entry.Open();
            var xml = XDocument.Load(s);
            var types = string.Join(' ', xml.Descendants().Select(e => (string?)e.Attribute("ContentType") ?? ""));
            if (types.Contains("spreadsheetml", StringComparison.OrdinalIgnoreCase)) return "xlsx";
            if (types.Contains("presentationml", StringComparison.OrdinalIgnoreCase)) return "pptx";
            return "docx";
        }
        catch
        {
            return "docx";
        }
        finally
        {
            zipStream.Position = pos;
        }
    }

    private string? ResolveLibreOffice()
    {
        if (!string.IsNullOrWhiteSpace(_options.LibreOfficePath) && File.Exists(_options.LibreOfficePath))
            return _options.LibreOfficePath;

        var candidates = new[]
        {
            @"C:\Program Files\LibreOffice\program\soffice.exe",
            @"C:\Program Files (x86)\LibreOffice\program\soffice.exe",
            "/usr/bin/soffice",
            "/usr/bin/libreoffice"
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    private async Task<ParsedDocument?> ConvertWithLibreOfficeAsync(
        MemoryStream source, string fileName, string soffice, CancellationToken ct)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        var targetExt = ext switch
        {
            ".xls" => "xlsx",
            ".ppt" => "pptx",
            _ => "docx"
        };

        var work = Path.Combine(Path.GetTempPath(), "knowledge-lo-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            var inputPath = Path.Combine(work, "input" + ext);
            await File.WriteAllBytesAsync(inputPath, source.ToArray(), ct);

            var psi = new ProcessStartInfo
            {
                FileName = soffice,
                Arguments = $"--headless --nologo --nolockcheck --nodefault --convert-to {targetExt} --outdir \"{work}\" \"{inputPath}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            if (proc is null) return null;
            await proc.WaitForExitAsync(ct);
            if (proc.ExitCode != 0)
            {
                var err = await proc.StandardError.ReadToEndAsync(ct);
                _logger.LogWarning("LibreOffice convert failed: {Err}", err);
                return null;
            }

            var output = Directory.GetFiles(work, "*." + targetExt).FirstOrDefault();
            if (output is null || !File.Exists(output)) return null;

            await using var fs = File.OpenRead(output);
            return targetExt switch
            {
                "xlsx" => await _xlsx.ParseAsync(fs, Path.GetFileName(output), ct),
                "pptx" => await _pptx.ParseAsync(fs, Path.GetFileName(output), ct),
                _ => await _docx.ParseAsync(fs, Path.GetFileName(output), ct)
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "LibreOffice conversion error");
            return null;
        }
        finally
        {
            try { Directory.Delete(work, true); } catch { /* ignore */ }
        }
    }
}
