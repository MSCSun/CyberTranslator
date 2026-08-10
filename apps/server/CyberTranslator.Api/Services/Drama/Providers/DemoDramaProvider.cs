using System.Diagnostics;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Drama.Providers;

/// <summary>演示 Provider：FFmpeg 生成占位图，无需外部 API。</summary>
public sealed class DemoDramaProvider : IDramaVideoProvider
{
    private readonly DramaOptions _options;
    private readonly ILogger<DemoDramaProvider> _logger;

    public DemoDramaProvider(IOptions<DramaOptions> options, ILogger<DemoDramaProvider> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public string ProviderName => "Demo";

    public Task<DramaAssetHandle> GenerateKeyframeAsync(DramaShotRequest request, string? apiKey, CancellationToken ct)
    {
        var path = Path.Combine(Path.GetTempPath(), $"drama-demo-{Guid.NewGuid():N}.png");
        CreatePlaceholderImage(path, request.ShotIndex, _options.FfmpegPath, _logger);
        return Task.FromResult(new DramaAssetHandle($"demo-kf-{request.ShotIndex}", ProviderName, path));
    }

    public Task<DramaClipHandle> GenerateClipAsync(
        DramaShotRequest request,
        string? apiKey,
        string? keyframePath,
        CancellationToken ct)
    {
        var frame = keyframePath;
        if (string.IsNullOrWhiteSpace(frame) || !File.Exists(frame))
        {
            frame = Path.Combine(Path.GetTempPath(), $"drama-demo-{Guid.NewGuid():N}.png");
            CreatePlaceholderImage(frame, request.ShotIndex, _options.FfmpegPath, _logger);
        }

        // Demo：用 FFmpeg 做 Ken Burns 产出 mp4，便于走通动态链路
        var outPath = Path.Combine(Path.GetTempPath(), $"drama-demo-clip-{Guid.NewGuid():N}.mp4");
        if (TryCreateKenBurnsClip(frame, outPath, Math.Max(2, request.DurationSec), _options.FfmpegPath, _logger))
        {
            return Task.FromResult(new DramaClipHandle($"demo-clip-{request.ShotIndex}", ProviderName, outPath));
        }

        return Task.FromResult(new DramaClipHandle($"demo-clip-{request.ShotIndex}", ProviderName, frame));
    }

    internal static bool TryCreateKenBurnsClip(
        string imagePath, string outputPath, double durationSec, string? ffmpegPath, ILogger? logger)
    {
        var ffmpeg = ResolveFfmpeg(ffmpegPath);
        if (ffmpeg is null) return false;
        var duration = Math.Max(2, durationSec);
        var fps = 25;
        var frames = Math.Max(fps, (int)Math.Round(duration * fps));
        var dur = duration.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var vf =
            $"scale=900:1600:force_original_aspect_ratio=increase,crop=900:1600," +
            $"zoompan=z='min(zoom+0.0015,1.15)':x='iw/2-(iw/zoom/2)':y='ih/2-(ih/zoom/2)':d={frames}:s=720x1280:fps={fps}";
        var args = $"-y -loop 1 -i \"{imagePath}\" -vf \"{vf}\" -t {dur} -c:v libx264 -pix_fmt yuv420p -an \"{outputPath}\"";
        try
        {
            RunProcess(ffmpeg, args, logger);
            return File.Exists(outputPath);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Demo Ken Burns clip failed");
            return false;
        }
    }

    public Task<DramaGenerationStatus> PollAsync(string externalJobId, string? apiKey, CancellationToken ct) =>
        Task.FromResult(new DramaGenerationStatus(externalJobId, true, false, 1, "completed", null, null));

    public Task<Stream> DownloadAsync(string url, CancellationToken ct)
    {
        if (File.Exists(url))
        {
            return Task.FromResult<Stream>(File.OpenRead(url));
        }

        throw new FileNotFoundException("Demo 资产不存在。", url);
    }

    internal static void CreatePlaceholderImage(string path, int index, string? ffmpegPath, ILogger? logger)
    {
        var ffmpeg = ResolveFfmpeg(ffmpegPath);
        if (ffmpeg is not null)
        {
            var hue = (index * 47) % 360;
            var color = $"hsl({hue},45%,35%)";
            var args = $"-y -f lavfi -i color=c={color}:s=720x1280:d=1 -frames:v 1 \"{path}\"";
            try
            {
                RunProcess(ffmpeg, args, logger);
                if (File.Exists(path)) return;
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "FFmpeg placeholder image failed");
            }
        }

        File.WriteAllBytes(path, MinimalPng);
    }

    private static string? ResolveFfmpeg(string? configured)
    {
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured)) return configured;
        foreach (var name in new[] { "ffmpeg", "ffmpeg.exe" })
        {
            var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var full = Path.Combine(dir.Trim(), name);
                if (File.Exists(full)) return full;
            }
        }

        return null;
    }

    private static void RunProcess(string exe, string args, ILogger? logger)
    {
        using var proc = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = exe,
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

        var stdoutTask = proc.StandardOutput.ReadToEndAsync();
        var stderrTask = proc.StandardError.ReadToEndAsync();
        if (!proc.WaitForExit(120_000))
        {
            try
            {
                proc.Kill(entireProcessTree: true);
            }
            catch
            {
                /* ignore */
            }

            logger?.LogWarning("FFmpeg timed out");
            return;
        }

        Task.WaitAll(stdoutTask, stderrTask);
        if (proc.ExitCode != 0)
        {
            logger?.LogWarning("FFmpeg exit {Code}: {Err}", proc.ExitCode, stderrTask.Result);
        }
    }

    // 1x1 blue PNG
    private static readonly byte[] MinimalPng =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x02, 0x00, 0x00, 0x00, 0x90, 0x77, 0x53,
        0xDE, 0x00, 0x00, 0x00, 0x0C, 0x49, 0x44, 0x41, 0x54, 0x08, 0xD7, 0x63, 0x60, 0x60, 0x60, 0x00,
        0x00, 0x00, 0x04, 0x00, 0x01, 0x27, 0x34, 0x27, 0x0A, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E,
        0x44, 0xAE, 0x42, 0x60, 0x82
    ];
}
