using System.Diagnostics;
using System.Globalization;
using System.Text;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Drama;

public interface IDramaComposeService
{
    Task<string> ComposeEpisodeAsync(
        Guid projectId,
        Guid episodeId,
        IReadOnlyList<DramaComposeShotInput> shots,
        string outputDirectory,
        CancellationToken ct);

    Task CreateMotionClipAsync(
        string keyframePath,
        string outputPath,
        double durationSec,
        string? cameraMove,
        CancellationToken ct);

    Task<string> MixBgmAsync(
        string videoPath,
        string bgmPath,
        string outputDirectory,
        CancellationToken ct,
        double volume = 0.18);

    Task<string> WriteSubtitlesAsync(
        Guid episodeId,
        DramaScriptDocument script,
        string outputDirectory,
        CancellationToken ct);
}

public sealed class DramaComposeService : IDramaComposeService
{
    private readonly DramaOptions _options;
    private readonly ILogger<DramaComposeService> _logger;

    public DramaComposeService(IOptions<DramaOptions> options, ILogger<DramaComposeService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<string> ComposeEpisodeAsync(
        Guid projectId,
        Guid episodeId,
        IReadOnlyList<DramaComposeShotInput> shots,
        string outputDirectory,
        CancellationToken ct)
    {
        Directory.CreateDirectory(outputDirectory);
        var ffmpeg = ResolveFfmpeg();
        if (ffmpeg is null)
        {
            throw new InvalidOperationException("未找到 FFmpeg，无法合成视频。请安装 FFmpeg 或配置 Drama:FfmpegPath。");
        }

        var segmentFiles = new List<string>();
        for (var i = 0; i < shots.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var shot = shots[i];
            var segPath = Path.Combine(outputDirectory, $"seg_{shot.Index:000}.mp4");
            await CreateSegmentAsync(ffmpeg, shot, segPath, ct);
            segmentFiles.Add(segPath);
        }

        var listFile = Path.Combine(outputDirectory, "concat.txt");
        await File.WriteAllLinesAsync(
            listFile,
            segmentFiles.Select(f => $"file '{f.Replace("'", "'\\''")}'"),
            ct);

        var outputPath = Path.Combine(outputDirectory, "final.mp4");
        var concatArgs = $"-y -f concat -safe 0 -i \"{listFile}\" -c copy \"{outputPath}\"";
        RunProcess(ffmpeg, concatArgs);
        return outputPath;
    }

    public async Task CreateMotionClipAsync(
        string keyframePath,
        string outputPath,
        double durationSec,
        string? cameraMove,
        CancellationToken ct)
    {
        if (!File.Exists(keyframePath))
        {
            throw new InvalidOperationException("分镜图不存在，无法生成动态镜头。");
        }

        var ffmpeg = ResolveFfmpeg()
            ?? throw new InvalidOperationException("未找到 FFmpeg，无法生成动态镜头。请安装 FFmpeg 或配置 Drama:FfmpegPath。");

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        var duration = Math.Max(1, durationSec);
        var fps = 25;
        var frames = Math.Max(fps, (int)Math.Round(duration * fps));
        var move = (cameraMove ?? "").Trim();

        // Ken Burns：按运镜关键词选择推近 / 拉远 / 轻微横移
        string zoomExpr;
        string xExpr;
        string yExpr;
        if (move.Contains("拉", StringComparison.Ordinal) || move.Contains("远", StringComparison.Ordinal))
        {
            zoomExpr = "if(eq(on,1),1.18,max(1.0,zoom-0.0018))";
            xExpr = "iw/2-(iw/zoom/2)";
            yExpr = "ih/2-(ih/zoom/2)";
        }
        else if (move.Contains("左", StringComparison.Ordinal))
        {
            zoomExpr = "1.12";
            xExpr = $"iw/2-(iw/zoom/2)+({frames}-on)*iw/({frames}*8)";
            yExpr = "ih/2-(ih/zoom/2)";
        }
        else if (move.Contains("右", StringComparison.Ordinal))
        {
            zoomExpr = "1.12";
            xExpr = $"iw/2-(iw/zoom/2)-(on)*iw/({frames}*8)";
            yExpr = "ih/2-(ih/zoom/2)";
        }
        else
        {
            // 默认推近
            zoomExpr = "min(zoom+0.0015,1.18)";
            xExpr = "iw/2-(iw/zoom/2)";
            yExpr = "ih/2-(ih/zoom/2)";
        }

        var dur = duration.ToString(CultureInfo.InvariantCulture);
        var vf =
            $"scale=900:1600:force_original_aspect_ratio=increase,crop=900:1600," +
            $"zoompan=z='{zoomExpr}':x='{xExpr}':y='{yExpr}':d={frames}:s=720x1280:fps={fps}," +
            $"fps={fps}";
        var args =
            $"-y -loop 1 -i \"{keyframePath}\" -vf \"{vf}\" -t {dur} " +
            $"-c:v libx264 -preset medium -crf 18 -pix_fmt yuv420p -an \"{outputPath}\"";
        await Task.Run(() => RunProcess(ffmpeg, args), ct);
    }

    public async Task<string> MixBgmAsync(
        string videoPath,
        string bgmPath,
        string outputDirectory,
        CancellationToken ct,
        double volume = 0.18)
    {
        var ffmpeg = ResolveFfmpeg()
            ?? throw new InvalidOperationException("未找到 FFmpeg，无法混入 BGM。");
        Directory.CreateDirectory(outputDirectory);
        var outputPath = Path.Combine(outputDirectory, "final_bgm.mp4");
        var vol = Math.Clamp(volume, 0.05, 0.45).ToString(CultureInfo.InvariantCulture);

        // 有对白轨时混音；无音轨时直接铺 BGM
        var args =
            $"-y -i \"{videoPath}\" -stream_loop -1 -i \"{bgmPath}\" " +
            $"-filter_complex \"[1:a]volume={vol},apad[bg];[0:a][bg]amix=inputs=2:duration=first:dropout_transition=2[a]\" " +
            $"-map 0:v -map \"[a]\" -c:v copy -c:a aac -shortest \"{outputPath}\"";

        try
        {
            await Task.Run(() => RunProcess(ffmpeg, args), ct);
            return outputPath;
        }
        catch
        {
            // 成片可能无音轨
            var fallback =
                $"-y -i \"{videoPath}\" -stream_loop -1 -i \"{bgmPath}\" " +
                $"-filter_complex \"[1:a]volume={vol}[a]\" -map 0:v -map \"[a]\" -c:v copy -c:a aac -shortest \"{outputPath}\"";
            await Task.Run(() => RunProcess(ffmpeg, fallback), ct);
            return outputPath;
        }
    }

    public async Task<string> WriteSubtitlesAsync(
        Guid episodeId,
        DramaScriptDocument script,
        string outputDirectory,
        CancellationToken ct)
    {
        Directory.CreateDirectory(outputDirectory);
        var srtPath = Path.Combine(outputDirectory, "subtitles.srt");
        var sb = new StringBuilder();
        var cursor = 0.0;
        var entry = 1;
        foreach (var shot in script.Shots)
        {
            var lines = new List<string>();
            if (!string.IsNullOrWhiteSpace(shot.Narration)) lines.Add(shot.Narration);
            if (shot.Dialogue is not null)
            {
                lines.AddRange(shot.Dialogue.Select(d => $"{d.Speaker}: {d.Text}"));
            }

            if (lines.Count > 0)
            {
                sb.AppendLine(entry.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine($"{FormatSrtTime(cursor)} --> {FormatSrtTime(cursor + shot.DurationSec)}");
                sb.AppendLine(string.Join('\n', lines));
                sb.AppendLine();
                entry++;
            }

            cursor += shot.DurationSec;
        }

        await File.WriteAllTextAsync(srtPath, sb.ToString(), Encoding.UTF8, ct);
        return srtPath;
    }

    private async Task CreateSegmentAsync(string ffmpeg, DramaComposeShotInput shot, string outputPath, CancellationToken ct)
    {
        var duration = shot.DurationSec.ToString(CultureInfo.InvariantCulture);
        var subtitle = EscapeDrawtext(shot.SubtitleText ?? $"Shot {shot.Index}");
        var fontOpt = ResolveDrawtextFontOption();
        // 有 TTS 配音时不再烧字幕，避免画面堆字；无对白时才轻量烧一行
        var burnText = string.IsNullOrWhiteSpace(shot.AudioPath);
        var draw = (!burnText || fontOpt is null)
            ? ""
            : $",drawtext={fontOpt}text='{subtitle}':fontcolor=white:fontsize=24:x=(w-text_w)/2:y=h-120";
        var drawCenter = (!burnText || fontOpt is null)
            ? ""
            : $",drawtext={fontOpt}text='{subtitle}':fontcolor=white:fontsize=28:x=(w-text_w)/2:y=(h-text_h)/2";

        var hasVoice = !string.IsNullOrWhiteSpace(shot.AudioPath) && File.Exists(shot.AudioPath);
        var hasSfx = !string.IsNullOrWhiteSpace(shot.SfxPath) && File.Exists(shot.SfxPath);
        var sfxVol = shot.IsClimax ? "0.55" : "0.38";
        var durNum = Math.Max(1, shot.DurationSec).ToString(CultureInfo.InvariantCulture);

        // 输入 0=画面；1=对白或静音；可选 2=音效。所有 -i 必须在 -vf 之前。
        // 关键：用 apad 把音轨铺满镜头时长，禁止 -shortest（否则会被短 TTS 裁成碎片镜头）
        var voiceInput = hasVoice
            ? $" -i \"{shot.AudioPath}\""
            : " -f lavfi -i anullsrc=channel_layout=mono:sample_rate=44100";
        var sfxInput = hasSfx ? $" -i \"{shot.SfxPath}\"" : "";

        string audioCodec;
        if (hasSfx)
        {
            audioCodec =
                $" -filter_complex \"[1:a]apad=whole_dur={durNum}[v];[2:a]volume={sfxVol},apad=whole_dur={durNum}[s];" +
                $"[v][s]amix=inputs=2:duration=longest:dropout_transition=1[aout]\" " +
                $"-map 0:v:0 -map \"[aout]\" -c:a aac -t {duration}";
        }
        else
        {
            audioCodec =
                $" -filter_complex \"[1:a]apad=whole_dur={durNum}[aout]\" " +
                $"-map 0:v:0 -map \"[aout]\" -c:a aac -t {duration}";
        }

        string args;
        if (!string.IsNullOrWhiteSpace(shot.MediaPath) && File.Exists(shot.MediaPath))
        {
            if (shot.IsVideo)
            {
                args =
                    $"-y -i \"{shot.MediaPath}\"{voiceInput}{sfxInput} " +
                    $"-vf \"scale=720:1280:force_original_aspect_ratio=decrease,pad=720:1280:(ow-iw)/2:(oh-ih)/2{draw}\" " +
                    $"-c:v libx264 -pix_fmt yuv420p{audioCodec} \"{outputPath}\"";
            }
            else
            {
                args =
                    $"-y -loop 1 -i \"{shot.MediaPath}\"{voiceInput}{sfxInput} " +
                    $"-vf \"scale=720:1280{draw}\" -c:v libx264 -pix_fmt yuv420p{audioCodec} \"{outputPath}\"";
            }
        }
        else
        {
            var hue = (shot.Index * 47) % 360;
            var vf = string.IsNullOrEmpty(drawCenter) ? "" : $" -vf \"{drawCenter.TrimStart(',')}\"";
            args =
                $"-y -f lavfi -i color=c=hsl({hue},45%,35%):s=720x1280:d={duration}{voiceInput}{sfxInput}{vf} " +
                $"-c:v libx264 -pix_fmt yuv420p{audioCodec} \"{outputPath}\"";
        }

        await Task.Run(() => RunProcess(ffmpeg, args), ct);
    }

    /// <summary>返回 drawtext 的 fontfile= 片段（含末尾冒号），或 null。</summary>
    private static string? ResolveDrawtextFontOption()
    {
        var candidates = new[]
        {
            @"C:\Windows\Fonts\msyh.ttc",
            @"C:\Windows\Fonts\msyhbd.ttc",
            @"C:\Windows\Fonts\simhei.ttf",
            @"C:\Windows\Fonts\simsun.ttc",
            @"C:\Windows\Fonts\arialuni.ttf",
            @"C:\Windows\Fonts\arial.ttf"
        };

        var font = candidates.FirstOrDefault(File.Exists);
        if (font is null) return null;

        // FFmpeg filter 路径：正斜杠 + 转义冒号
        var escaped = font.Replace('\\', '/').Replace(":", "\\:");
        return $"fontfile='{escaped}':";
    }

    private static string FormatSrtTime(double seconds)
    {
        var ts = TimeSpan.FromSeconds(seconds);
        return $"{(int)ts.TotalHours:00}:{ts.Minutes:00}:{ts.Seconds:00},{ts.Milliseconds:000}";
    }

    private static string EscapeDrawtext(string text)
    {
        return text
            .Replace("\\", "\\\\")
            .Replace(":", "\\:")
            .Replace("'", "\\'")
            .Replace("\n", " ");
    }

    private string? ResolveFfmpeg()
    {
        if (!string.IsNullOrWhiteSpace(_options.FfmpegPath) && File.Exists(_options.FfmpegPath))
        {
            return _options.FfmpegPath;
        }

        foreach (var name in new[] { "ffmpeg", "ffmpeg.exe" })
        {
            var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var full = Path.Combine(dir.Trim(), name);
                if (File.Exists(full)) return full;
            }
        }

        // 常见安装 / 便携路径
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "ffmpeg", "ffmpeg.exe"),
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "tools", "ffmpeg", "ffmpeg.exe"),
            @"C:\ffmpeg\bin\ffmpeg.exe",
            @"C:\Program Files\ffmpeg\bin\ffmpeg.exe",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft", "WinGet", "Packages")
        };

        foreach (var c in candidates)
        {
            try
            {
                if (Directory.Exists(c))
                {
                    var found = Directory.EnumerateFiles(c, "ffmpeg.exe", SearchOption.AllDirectories).FirstOrDefault();
                    if (found is not null) return found;
                }
                else if (File.Exists(c))
                {
                    return Path.GetFullPath(c);
                }
            }
            catch
            {
                /* ignore */
            }
        }

        // 仓库 tools/ffmpeg/**
        try
        {
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
            var tools = Path.Combine(root, "tools", "ffmpeg");
            if (Directory.Exists(tools))
            {
                var found = Directory.EnumerateFiles(tools, "ffmpeg.exe", SearchOption.AllDirectories).FirstOrDefault();
                if (found is not null) return found;
            }
        }
        catch
        {
            /* ignore */
        }

        return null;
    }

    private void RunProcess(string ffmpeg, string args)
    {
        using var proc = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = ffmpeg,
                Arguments = args,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        if (!proc.Start())
        {
            throw new InvalidOperationException("无法启动 FFmpeg。");
        }

        // 必须先异步读完 stdout/stderr，再 WaitForExit，否则管道缓冲区满会卡死直至超时
        var stdoutTask = proc.StandardOutput.ReadToEndAsync();
        var stderrTask = proc.StandardError.ReadToEndAsync();
        if (!proc.WaitForExit(300_000))
        {
            try
            {
                proc.Kill(entireProcessTree: true);
            }
            catch
            {
                /* ignore */
            }

            throw new InvalidOperationException("FFmpeg 超时未退出。");
        }

        Task.WaitAll(stdoutTask, stderrTask);
        if (proc.ExitCode != 0)
        {
            var err = stderrTask.Result ?? "";
            _logger.LogWarning("FFmpeg failed: {Err}", err);
            // 取尾部：真正错误通常在 stderr 末尾，前面多是版本 banner
            var snippet = err.Length <= 500 ? err : err[^500..];
            throw new InvalidOperationException($"FFmpeg 合成失败：{snippet}");
        }
    }
}
