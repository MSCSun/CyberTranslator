using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging;

namespace CyberTranslator.Core.Media;

public static class AudioProbeService
{
    public static async Task<double?> GetDurationSecondsAsync(string audioPath, ILogger logger, CancellationToken ct)
    {
        var ffprobe = FindExecutable("ffprobe", "ffprobe.exe");
        if (ffprobe is null) return null;

        var args =
            $"-v error -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 \"{audioPath}\"";
        var output = await RunProcessAsync(ffprobe, args, logger, ct);
        if (double.TryParse(output.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var duration))
            return duration;

        return null;
    }

    private static string? FindExecutable(string unixName, string windowsName)
    {
        foreach (var name in new[] { unixName, windowsName })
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

    private static async Task<string> RunProcessAsync(
        string fileName,
        string arguments,
        ILogger logger,
        CancellationToken ct)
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
        var stdout = await process.StandardOutput.ReadToEndAsync(ct);
        var stderr = await process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);

        if (process.ExitCode != 0)
            logger.LogWarning("Process {File} failed: {Stderr}", fileName, stderr);

        return string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
    }
}
