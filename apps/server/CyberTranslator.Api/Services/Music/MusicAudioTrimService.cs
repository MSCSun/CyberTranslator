using System.Diagnostics;

namespace CyberTranslator.Api.Services.Music;

public static class MusicAudioTrimService
{
    public static async Task TrimAsync(
        string inputPath,
        string outputPath,
        double startSeconds,
        double endSeconds,
        bool fadeIn,
        bool fadeOut,
        ILogger logger,
        CancellationToken ct)
    {
        if (endSeconds <= startSeconds)
        {
            throw new InvalidOperationException("结束时间必须大于开始时间。");
        }

        var ffmpeg = FindFfmpeg();
        if (ffmpeg is null)
        {
            logger.LogWarning("FFmpeg not found, copying source audio without trim");
            File.Copy(inputPath, outputPath, true);
            return;
        }

        var duration = endSeconds - startSeconds;
        var filters = new List<string>();
        if (fadeIn) filters.Add("afade=t=in:st=0:d=1");
        if (fadeOut) filters.Add($"afade=t=out:st={Math.Max(0, duration - 1):0.###}:d=1");
        var filter = filters.Count > 0 ? $"-af \"{string.Join(',', filters)}\"" : string.Empty;

        var args = $"-y -ss {startSeconds:0.###} -i \"{inputPath}\" -t {duration:0.###} {filter} \"{outputPath}\"";
        await RunProcessAsync(ffmpeg, args, logger, ct);
    }

    private static string? FindFfmpeg()
    {
        var paths = new[] { "ffmpeg", "ffmpeg.exe" };
        foreach (var name in paths)
        {
            var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = Path.Combine(dir, name);
                if (File.Exists(candidate)) return candidate;
            }
        }

        return null;
    }

    private static async Task RunProcessAsync(string fileName, string arguments, ILogger logger, CancellationToken ct)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.Start();
        var stderr = await process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        if (process.ExitCode != 0)
        {
            logger.LogWarning("FFmpeg failed: {Stderr}", stderr);
            throw new InvalidOperationException($"音频裁剪失败：{stderr}");
        }
    }
}
