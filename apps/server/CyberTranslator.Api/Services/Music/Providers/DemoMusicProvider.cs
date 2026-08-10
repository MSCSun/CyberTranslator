using System.Collections.Concurrent;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Music.Providers;

/// <summary>开发/演示用 Provider：生成短 WAV  tone，无需外部 API。</summary>
public sealed class DemoMusicProvider : IMusicProvider
{
    private readonly ConcurrentDictionary<string, DemoJob> _jobs = new();
    private readonly MusicOptions _options;

    public DemoMusicProvider(IOptions<MusicOptions> options)
    {
        _options = options.Value;
    }

    public string ProviderName => "Demo";

    public Task<MusicGenerationHandle> SubmitAsync(
        MusicGenerationRequest request,
        string? apiKey,
        CancellationToken ct)
    {
        var id = Guid.NewGuid().ToString("N");
        var duration = Math.Clamp(request.DurationSeconds, 3, Math.Min(30, _options.MaxDurationSeconds));
        _jobs[id] = new DemoJob(DateTime.UtcNow, duration, request.StylePrompt ?? "demo");
        return Task.FromResult(new MusicGenerationHandle(id, ProviderName));
    }

    public Task<MusicGenerationStatus> PollAsync(string externalJobId, string? apiKey, CancellationToken ct)
    {
        if (!_jobs.TryGetValue(externalJobId, out var job))
        {
            return Task.FromResult(new MusicGenerationStatus(
                externalJobId, false, true, 1, "failed", "演示任务不存在。", null));
        }

        var elapsed = DateTime.UtcNow - job.SubmittedAt;
        if (elapsed.TotalSeconds < 2)
        {
            return Task.FromResult(new MusicGenerationStatus(
                externalJobId, false, false, 0.4, "processing", null, null));
        }

        return Task.FromResult(new MusicGenerationStatus(
            externalJobId, true, false, 1, "succeeded", null, $"demo://{externalJobId}"));
    }

    public Task<Stream> DownloadAudioAsync(
        string externalJobId,
        string? outputUrl,
        string? apiKey,
        CancellationToken ct)
    {
        if (!_jobs.TryGetValue(externalJobId, out var job))
        {
            throw new InvalidOperationException("演示任务不存在。");
        }

        var wav = DemoWavGenerator.CreateTone(job.DurationSeconds, 440);
        return Task.FromResult<Stream>(new MemoryStream(wav));
    }

    private sealed record DemoJob(DateTime SubmittedAt, int DurationSeconds, string Prompt);
}

internal static class DemoWavGenerator
{
    public static byte[] CreateTone(int durationSeconds, double frequencyHz)
    {
        const int sampleRate = 22050;
        const short channels = 1;
        const short bitsPerSample = 16;
        var sampleCount = sampleRate * durationSeconds;
        var dataSize = sampleCount * channels * (bitsPerSample / 8);
        using var ms = new MemoryStream(44 + dataSize);
        using var writer = new BinaryWriter(ms);

        writer.Write("RIFF"u8.ToArray());
        writer.Write(36 + dataSize);
        writer.Write("WAVE"u8.ToArray());
        writer.Write("fmt "u8.ToArray());
        writer.Write(16);
        writer.Write((short)1);
        writer.Write(channels);
        writer.Write(sampleRate);
        writer.Write(sampleRate * channels * (bitsPerSample / 8));
        writer.Write((short)(channels * (bitsPerSample / 8)));
        writer.Write(bitsPerSample);
        writer.Write("data"u8.ToArray());
        writer.Write(dataSize);

        for (var i = 0; i < sampleCount; i++)
        {
            var t = (double)i / sampleRate;
            var amplitude = Math.Sin(2 * Math.PI * frequencyHz * t) * 0.25;
            writer.Write((short)(amplitude * short.MaxValue));
        }

        return ms.ToArray();
    }
}
