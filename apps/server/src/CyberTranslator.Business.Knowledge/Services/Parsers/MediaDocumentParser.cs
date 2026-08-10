using System.Diagnostics;
using System.Text;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Business.Knowledge.Abstractions;
using CyberTranslator.Business.Knowledge.Models;
using CyberTranslator.Core.Media;

using Microsoft.Extensions.Options;

namespace CyberTranslator.Business.Knowledge.Services.Parsers;

/// <summary>
/// 音视频：优先 Whisper 转写（保留时间戳字符串）；结构化父子块由 ModalityRouter 构建。
/// </summary>
public sealed class MediaDocumentParser : IDocumentParser
{
    private static readonly string[] AudioExts =
        [".mp3", ".wav", ".m4a", ".aac", ".flac", ".ogg", ".wma", ".opus"];

    private static readonly string[] VideoExts =
        [".mp4", ".mkv", ".webm", ".mov", ".avi", ".wmv", ".m4v", ".mpeg", ".mpg"];

    private readonly KnowledgeOptions _options;
    private readonly IFfmpegPathProvider _ffmpegPath;
    private readonly IWhisperTranscriptionClient _whisper;
    private readonly ILogger<MediaDocumentParser> _logger;

    public MediaDocumentParser(
        IOptions<KnowledgeOptions> options,
        IFfmpegPathProvider ffmpegPath,
        IWhisperTranscriptionClient whisper,
        ILogger<MediaDocumentParser> logger)
    {
        _options = options.Value;
        _ffmpegPath = ffmpegPath;
        _whisper = whisper;
        _logger = logger;
    }

    public bool CanParse(string fileName, string? mimeType)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (AudioExts.Contains(ext) || VideoExts.Contains(ext)) return true;
        if (mimeType is null) return false;
        return mimeType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)
               || mimeType.StartsWith("video/", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<ParsedDocument> ParseAsync(Stream stream, string fileName, CancellationToken ct)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        var title = Path.GetFileNameWithoutExtension(fileName);
        var work = Path.Combine(Path.GetTempPath(), "knowledge-media-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        var mediaPath = Path.Combine(work, "media" + (string.IsNullOrWhiteSpace(ext) ? ".bin" : ext));

        try
        {
            await using (var fs = File.Create(mediaPath))
                await stream.CopyToAsync(fs, ct);

            var sb = new StringBuilder();
            sb.AppendLine($"标题：{title}");
            sb.AppendLine($"文件名：{Path.GetFileName(fileName)}");
            sb.AppendLine($"类型：{(AudioExts.Contains(ext) ? "音频" : "视频")}（{ext}）");

            var duration = await AudioProbeService.GetDurationSecondsAsync(mediaPath, _logger, ct);
            if (duration is > 0)
                sb.AppendLine($"时长：{duration.Value:F1} 秒");

            string? transcript = null;
            if (_options.EnableMediaTranscription && _whisper.IsConfigured)
            {
                try
                {
                    var audioForWhisper = mediaPath;
                    if (VideoExts.Contains(ext))
                    {
                        var extracted = Path.Combine(work, "audio.wav");
                        if (await ExtractAudioAsync(mediaPath, extracted, ct))
                            audioForWhisper = extracted;
                    }

                    var segments = await _whisper.TranscribeAsync(audioForWhisper, ct);
                    if (segments.Count > 0)
                    {
                        transcript = string.Join("\n", segments.Select(s =>
                            $"[{s.StartSeconds:F1}-{s.EndSeconds:F1}] {s.Text}"));
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Media transcription failed for {File}", fileName);
                    sb.AppendLine($"转写备注：Whisper 失败（{ex.Message}），已仅用元数据入库。");
                }
            }
            else if (_options.EnableMediaTranscription && !_whisper.IsConfigured)
            {
                sb.AppendLine(
                    "转写备注：未配置 Music:WhisperApiBaseUrl / WhisperApiKey，已仅用元数据入库。可配置后重索引以补充转写。");
            }

            if (!string.IsNullOrWhiteSpace(transcript))
            {
                sb.AppendLine();
                sb.AppendLine("## 转写文本");
                sb.AppendLine(transcript);
            }
            else
            {
                sb.AppendLine();
                sb.AppendLine("## 内容摘要");
                sb.AppendLine($"{title}。这是一份{(AudioExts.Contains(ext) ? "音频" : "视频")}资料，文件扩展名 {ext}。");
                if (duration is > 0)
                    sb.AppendLine($"媒体时长约 {duration.Value:F0} 秒。");
            }

            return new ParsedDocument(title, OpenXmlHelpers.Normalize(sb.ToString()), "zh");
        }
        finally
        {
            try { Directory.Delete(work, true); } catch { /* ignore */ }
        }
    }

    public async Task<bool> ExtractAudioAsync(string videoPath, string wavPath, CancellationToken ct)
    {
        var ffmpeg = ResolveFfmpeg();
        if (ffmpeg is null)
        {
            _logger.LogWarning("ffmpeg not found; skip audio extract for video.");
            return false;
        }

        var psi = new ProcessStartInfo
        {
            FileName = ffmpeg,
            Arguments = $"-y -i \"{videoPath}\" -vn -acodec pcm_s16le -ar 16000 -ac 1 \"{wavPath}\"",
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using var proc = Process.Start(psi);
        if (proc is null) return false;
        await proc.WaitForExitAsync(ct);
        return proc.ExitCode == 0 && File.Exists(wavPath);
    }

    private string? ResolveFfmpeg()
    {
        if (!string.IsNullOrWhiteSpace(_options.FfmpegPath) && File.Exists(_options.FfmpegPath))
            return _options.FfmpegPath;
        if (!string.IsNullOrWhiteSpace(_ffmpegPath.FfmpegPath) && File.Exists(_ffmpegPath.FfmpegPath))
            return _ffmpegPath.FfmpegPath;

        foreach (var name in new[] { "ffmpeg", "ffmpeg.exe" })
        {
            var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = Path.Combine(dir, name);
                if (File.Exists(candidate)) return candidate;
            }
        }

        return null;
    }
}
