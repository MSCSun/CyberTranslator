using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Drama;

/// <summary>
/// 镜头音效：按 sfx 关键词用 FFmpeg lavfi 合成短效，混入成片（不依赖外部生成模型）。
/// </summary>
public interface IDramaSfxService
{
    Task<string?> CreateSfxAsync(string? sfxHint, double durationSec, string outputDirectory, int shotIndex, CancellationToken ct);
}

public sealed class DramaSfxService : IDramaSfxService
{
    private readonly DramaOptions _options;
    private readonly ILogger<DramaSfxService> _logger;

    public DramaSfxService(IOptions<DramaOptions> options, ILogger<DramaSfxService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<string?> CreateSfxAsync(
        string? sfxHint, double durationSec, string outputDirectory, int shotIndex, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(sfxHint)) return null;

        var ffmpeg = ResolveFfmpeg();
        if (ffmpeg is null)
        {
            _logger.LogWarning("未找到 FFmpeg，跳过音效生成");
            return null;
        }

        Directory.CreateDirectory(outputDirectory);
        var path = Path.Combine(outputDirectory, $"sfx_{shotIndex:000}.wav");
        var dur = Math.Clamp(durationSec, 1.5, 12).ToString(CultureInfo.InvariantCulture);
        var filter = BuildLavfi(sfxHint);

        // 生成单声道 wav，音量压低，避免盖过对白
        var args =
            $"-y -f lavfi -i \"{filter}\" -t {dur} -ac 1 -ar 44100 -filter:a \"volume=0.35\" \"{path}\"";

        try
        {
            await Task.Run(() => RunProcess(ffmpeg, args), ct);
            return File.Exists(path) && new FileInfo(path).Length > 44 ? path : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "音效生成失败 shot={Index} hint={Hint}", shotIndex, sfxHint);
            return null;
        }
    }

    internal static string BuildLavfi(string hint)
    {
        var h = hint.Trim().ToLowerInvariant();

        if (Regex.IsMatch(h, "心跳|heart"))
            return "sine=frequency=55:sample_rate=44100,afreqshift=shift=0,volume=0.8";
        if (Regex.IsMatch(h, "门|door|吱|开锁|钥匙"))
            return "anoisesrc=color=brown:sample_rate=44100,highpass=f=800,lowpass=f=3200,volume=0.9";
        if (Regex.IsMatch(h, "风|wind|呼啸"))
            return "anoisesrc=color=pink:sample_rate=44100,lowpass=f=600,volume=0.55";
        if (Regex.IsMatch(h, "雨|rain"))
            return "anoisesrc=color=white:sample_rate=44100,highpass=f=2000,volume=0.4";
        if (Regex.IsMatch(h, "脚步|foot|走|踩"))
            return "anoisesrc=color=brown:sample_rate=44100,highpass=f=120,lowpass=f=900,volume=0.7";
        if (Regex.IsMatch(h, "尖叫|惊|喊|哭|哭喊"))
            return "sine=frequency=880:sample_rate=44100,tremolo=f=8:d=0.7,volume=0.45";
        if (Regex.IsMatch(h, "爆炸|轰|撞击|摔|碎"))
            return "anoisesrc=color=brown:sample_rate=44100,lowpass=f=400,afade=t=out:st=0.2:d=0.8,volume=1.1";
        if (Regex.IsMatch(h, "紧张|悬疑|暗|恐怖|阴|诡异|氛围|drone"))
            return "sine=frequency=42:sample_rate=44100,afreqshift=shift=0,volume=0.5";
        if (Regex.IsMatch(h, "钟|滴答|tick|clock"))
            return "sine=frequency=1200:sample_rate=44100,afade=t=out:st=0.05:d=0.08,volume=0.6";

        // 默认环境底噪
        return "anoisesrc=color=pink:sample_rate=44100,lowpass=f=500,volume=0.28";
    }

    private string? ResolveFfmpeg()
    {
        if (!string.IsNullOrWhiteSpace(_options.FfmpegPath) && File.Exists(_options.FfmpegPath))
            return _options.FfmpegPath;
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

    private static void RunProcess(string ffmpeg, string args)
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
        if (!proc.Start()) throw new InvalidOperationException("无法启动 FFmpeg。");
        var stdout = proc.StandardOutput.ReadToEndAsync();
        var stderr = proc.StandardError.ReadToEndAsync();
        if (!proc.WaitForExit(60_000))
        {
            try { proc.Kill(entireProcessTree: true); } catch { /* ignore */ }
            throw new InvalidOperationException("FFmpeg 音效生成超时。");
        }
        Task.WaitAll(stdout, stderr);
        if (proc.ExitCode != 0)
            throw new InvalidOperationException($"FFmpeg 音效失败：{stderr.Result[..Math.Min(200, stderr.Result.Length)]}");
    }
}
