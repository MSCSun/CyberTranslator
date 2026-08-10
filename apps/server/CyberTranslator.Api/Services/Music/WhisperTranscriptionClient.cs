using CyberTranslator.Core.Media;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using CyberTranslator.Api.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Music;

public sealed class WhisperTranscriptionClient : IWhisperTranscriptionClient
{
    private readonly MusicOptions _options;
    private readonly ILogger<WhisperTranscriptionClient> _logger;
    private readonly HttpClient _httpClient;

    public WhisperTranscriptionClient(IOptions<MusicOptions> options, ILogger<WhisperTranscriptionClient> logger)
    {
        _options = options.Value;
        _logger = logger;
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(Math.Max(60, _options.WhisperTimeoutSeconds))
        };
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.WhisperApiKey)
        && !string.IsNullOrWhiteSpace(_options.WhisperApiBaseUrl);

    public async Task<IReadOnlyList<WhisperSegment>> TranscribeAsync(string audioPath, CancellationToken ct)
    {
        if (!IsConfigured)
        {
            return Array.Empty<WhisperSegment>();
        }

        var baseUrl = _options.WhisperApiBaseUrl!.Trim().TrimEnd('/');
        if (baseUrl.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
        {
            baseUrl = baseUrl[..^3];
        }

        var endpoint = $"{baseUrl}/v1/audio/transcriptions";
        await using var stream = File.OpenRead(audioPath);
        using var content = new MultipartFormDataContent();
        content.Add(new StreamContent(stream), "file", Path.GetFileName(audioPath));
        content.Add(new StringContent(_options.WhisperModel), "model");
        content.Add(new StringContent("verbose_json"), "response_format");
        content.Add(new StringContent("segment"), "timestamp_granularities[]");

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.WhisperApiKey);

        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            _logger.LogWarning("Whisper transcription failed: {Status} {Body}", response.StatusCode, body);
            throw new InvalidOperationException($"Whisper 转写失败：{response.StatusCode}");
        }

        var payload = await response.Content.ReadFromJsonAsync<WhisperVerboseResponse>(cancellationToken: ct);
        return payload?.Segments?
            .Where(s => !string.IsNullOrWhiteSpace(s.Text))
            .Select(s => new WhisperSegment(s.Start, s.End, s.Text.Trim()))
            .ToList()
            ?? [];
    }

    private sealed class WhisperVerboseResponse
    {
        [JsonPropertyName("segments")]
        public List<WhisperSegmentDto>? Segments { get; set; }
    }

    private sealed class WhisperSegmentDto
    {
        [JsonPropertyName("start")]
        public double Start { get; set; }

        [JsonPropertyName("end")]
        public double End { get; set; }

        [JsonPropertyName("text")]
        public string Text { get; set; } = string.Empty;
    }
}

public static class MusicAudioProbeService
{
    public static async Task<double?> GetDurationSecondsAsync(string audioPath, ILogger logger, CancellationToken ct)
    {
        var ffprobe = FindExecutable("ffprobe", "ffprobe.exe");
        if (ffprobe is null) return null;

        var args =
            $"-v error -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 \"{audioPath}\"";
        var output = await RunProcessAsync(ffprobe, args, logger, ct);
        if (double.TryParse(output.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var duration))
        {
            return duration;
        }

        return null;
    }

    public static async Task<IReadOnlyList<AudioRegion>> DetectVocalRegionsAsync(
        string audioPath,
        double durationSeconds,
        ILogger logger,
        CancellationToken ct)
    {
        var ffmpeg = FindExecutable("ffmpeg", "ffmpeg.exe");
        if (ffmpeg is null) return Array.Empty<AudioRegion>();

        var args =
            $"-i \"{audioPath}\" -af silencedetect=noise=-35dB:d=0.25 -f null -";
        var stderr = await RunProcessAsync(ffmpeg, args, logger, ct, expectFailure: true);
        return ParseVocalRegions(stderr, durationSeconds);
    }

    public static (double? FirstSound, double? LastSound) DetectSoundBounds(
        string ffmpegLog,
        double durationSeconds)
    {
        var regions = ParseVocalRegions(ffmpegLog, durationSeconds);
        if (regions.Count == 0) return (null, null);
        return (regions.Min(r => r.StartSeconds), regions.Max(r => r.EndSeconds));
    }

    private static IReadOnlyList<AudioRegion> ParseVocalRegions(string ffmpegLog, double durationSeconds = 0)
    {
        var silenceStarts = new List<double>();
        var silenceEnds = new List<double>();

        foreach (var line in ffmpegLog.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.Contains("silence_start:", StringComparison.Ordinal))
            {
                var value = trimmed.Split(':', 2)[1].Trim();
                if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var start))
                {
                    silenceStarts.Add(start);
                }
            }
            else if (trimmed.Contains("silence_end:", StringComparison.Ordinal))
            {
                var parts = trimmed.Split(':', 2)[1].Trim().Split('|', 2);
                if (double.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var end))
                {
                    silenceEnds.Add(end);
                }
            }
        }

        var regions = new List<AudioRegion>();
        var cursor = 0d;
        var count = Math.Min(silenceStarts.Count, silenceEnds.Count);

        for (var i = 0; i < count; i++)
        {
            if (silenceStarts[i] > cursor + 0.15)
            {
                regions.Add(new AudioRegion(cursor, silenceStarts[i]));
            }

            cursor = silenceEnds[i];
        }

        if (durationSeconds > cursor + 0.15)
        {
            regions.Add(new AudioRegion(cursor, durationSeconds));
        }
        else if (regions.Count == 0 && durationSeconds > 0)
        {
            regions.Add(new AudioRegion(0, durationSeconds));
        }

        return MergeNearbyRegions(regions);
    }

    private static IReadOnlyList<AudioRegion> MergeNearbyRegions(IReadOnlyList<AudioRegion> regions)
    {
        if (regions.Count <= 1) return regions;

        var merged = new List<AudioRegion> { regions[0] };
        for (var i = 1; i < regions.Count; i++)
        {
            var prev = merged[^1];
            var current = regions[i];
            if (current.StartSeconds - prev.EndSeconds < 0.35)
            {
                merged[^1] = new AudioRegion(prev.StartSeconds, Math.Max(prev.EndSeconds, current.EndSeconds));
            }
            else
            {
                merged.Add(current);
            }
        }

        return merged;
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
        CancellationToken ct,
        bool expectFailure = false)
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

        if (!expectFailure && process.ExitCode != 0)
        {
            logger.LogWarning("Process {File} failed: {Stderr}", fileName, stderr);
        }

        return string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
    }
}
