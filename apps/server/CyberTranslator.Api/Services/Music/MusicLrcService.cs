using CyberTranslator.Core.Media;
using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Api.Models;

using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;

using Microsoft.AspNetCore.Hosting;

using Microsoft.Extensions.Options;



namespace CyberTranslator.Api.Services.Music;



public interface IMusicLrcService

{

    Task<GenerateMusicLrcResponse> GenerateAsync(

        Guid userId,

        Guid projectId,

        Guid trackId,

        CancellationToken ct);



    Task<bool> TryApplySunoTimelineAsync(

        Guid userId,

        Guid projectId,

        Guid trackId,

        string externalJobId,

        string? apiKey,

        CancellationToken ct);

}



public sealed class MusicLrcService : IMusicLrcService

{

    private readonly IMusicStore _store;

    private readonly IWhisperTranscriptionClient _whisper;

    private readonly ISunoLyricsTimelineClient _sunoTimeline;

    private readonly IMusicLrcAlignService _llmAlign;

    private readonly MusicProviderRouter _providerRouter;

    private readonly MusicOptions _options;

    private readonly IWebHostEnvironment _environment;

    private readonly ILogger<MusicLrcService> _logger;



    public MusicLrcService(

        IMusicStore store,

        IWhisperTranscriptionClient whisper,

        ISunoLyricsTimelineClient sunoTimeline,

        IMusicLrcAlignService llmAlign,

        MusicProviderRouter providerRouter,

        IOptions<MusicOptions> options,

        IWebHostEnvironment environment,

        ILogger<MusicLrcService> logger)

    {

        _store = store;

        _whisper = whisper;

        _sunoTimeline = sunoTimeline;

        _llmAlign = llmAlign;

        _providerRouter = providerRouter;

        _options = options.Value;

        _environment = environment;

        _logger = logger;

    }



    public async Task<GenerateMusicLrcResponse> GenerateAsync(

        Guid userId,

        Guid projectId,

        Guid trackId,

        CancellationToken ct)

    {

        if (await _store.FindProjectAsync(userId, projectId) is null)

        {

            throw new InvalidOperationException("项目不存在。");

        }



        var track = await _store.FindTrackAsync(projectId, trackId)

            ?? throw new InvalidOperationException("曲目不存在。");



        if (string.IsNullOrWhiteSpace(track.AudioPath))

        {

            throw new InvalidOperationException("请先生成或上传音频后再生成 LRC。");

        }



        var audioPath = ResolveStoragePath(track.AudioPath);

        if (!File.Exists(audioPath))

        {

            throw new InvalidOperationException("音频文件不存在，请重新生成。");

        }



        var durationSeconds = await MusicAudioProbeService.GetDurationSecondsAsync(audioPath, _logger, ct)

            ?? (track.DurationMs > 0 ? track.DurationMs / 1000d : 0);



        if (durationSeconds <= 0)

        {

            throw new InvalidOperationException("无法读取音频时长，请确认已安装 ffprobe 或重新生成音频。");

        }



        var parsedLines = LrcTextHelper.ParsePlainLyrics(track.Lyrics);

        var singableLines = LrcTextHelper.SingableLines(parsedLines);



        if (singableLines.Count == 0 && !_whisper.IsConfigured && !await HasSunoTimelineSourceAsync(trackId, ct))

        {

            throw new InvalidOperationException(

                "请先填写歌词。Suno 生成的曲目可自动拉取时间轴；也可配置 Whisper 或 DeepSeek 音乐模型。");

        }



        var source = "estimated";

        IReadOnlyList<double> timestamps;

        IReadOnlyList<LyricContentLine> outputLines = parsedLines;



        var sunoApplied = await TryBuildFromSunoAsync(userId, trackId, parsedLines, durationSeconds, ct);

        if (sunoApplied is not null)

        {

            outputLines = sunoApplied.Value.Lines;

            timestamps = sunoApplied.Value.Timestamps;

            source = "suno-timing";

        }

        else if (_whisper.IsConfigured)

        {

            (outputLines, timestamps, source) = await BuildWithWhisperAsync(

                trackId, parsedLines, singableLines, audioPath, durationSeconds, ct);

        }

        else if (singableLines.Count > 0)

        {

            (timestamps, source) = await BuildWithLlmOrFallbackAsync(

                userId, singableLines, audioPath, durationSeconds, ct);

            outputLines = EnsureOutputLines(parsedLines, singableLines);

        }

        else

        {

            (timestamps, source) = await BuildFallbackTimestampsAsync(

                singableLines, audioPath, durationSeconds, ct);

            outputLines = EnsureOutputLines(parsedLines, singableLines);

        }



        var lrc = LrcTextHelper.FormatLrc(outputLines, timestamps);

        if (string.IsNullOrWhiteSpace(lrc))

        {

            throw new InvalidOperationException("未能从音频生成有效 LRC，请确认音频含人声或已填写歌词。");

        }



        track.Lyrics = lrc;

        if (track.DurationMs <= 0)

        {

            track.DurationMs = (int)Math.Round(durationSeconds * 1000);

        }

        track.UpdatedAt = DateTime.UtcNow;

        await _store.UpdateTrackAsync(track);



        return new GenerateMusicLrcResponse(

            lrc,

            source,

            LrcTextHelper.SingableLines(outputLines).Count,

            _whisper.IsConfigured);

    }



    public async Task<bool> TryApplySunoTimelineAsync(

        Guid userId,

        Guid projectId,

        Guid trackId,

        string externalJobId,

        string? apiKey,

        CancellationToken ct)

    {

        if (await _store.FindProjectAsync(userId, projectId) is null) return false;



        var track = await _store.FindTrackAsync(projectId, trackId);

        if (track is null || string.IsNullOrWhiteSpace(track.AudioPath)) return false;



        var parsedLines = LrcTextHelper.ParsePlainLyrics(track.Lyrics);

        var durationSeconds = track.DurationMs > 0 ? track.DurationMs / 1000d : 0;

        if (durationSeconds <= 0 && File.Exists(ResolveStoragePath(track.AudioPath)))

        {

            durationSeconds = await MusicAudioProbeService.GetDurationSecondsAsync(

                ResolveStoragePath(track.AudioPath), _logger, ct) ?? 0;

        }



        var built = await TryBuildFromSunoAsync(userId, trackId, parsedLines, durationSeconds, ct, externalJobId, apiKey);

        if (built is null) return false;



        var lrc = LrcTextHelper.FormatLrc(built.Value.Lines, built.Value.Timestamps);

        if (string.IsNullOrWhiteSpace(lrc)) return false;



        track.Lyrics = lrc;

        if (durationSeconds > 0 && track.DurationMs <= 0)

        {

            track.DurationMs = (int)Math.Round(durationSeconds * 1000);

        }

        track.UpdatedAt = DateTime.UtcNow;

        await _store.UpdateTrackAsync(track);

        return true;

    }



    private async Task<bool> HasSunoTimelineSourceAsync(Guid trackId, CancellationToken ct)

    {

        var job = await _store.FindLatestCompletedJobForTrackAsync(trackId, "Suno");

        return job is not null && !string.IsNullOrWhiteSpace(job.ExternalJobId);

    }



    private async Task<(IReadOnlyList<LyricContentLine> Lines, IReadOnlyList<double> Timestamps)?> TryBuildFromSunoAsync(

        Guid userId,

        Guid trackId,

        IReadOnlyList<LyricContentLine> parsedLines,

        double durationSeconds,

        CancellationToken ct,

        string? externalJobId = null,

        string? apiKey = null)

    {

        if (string.IsNullOrWhiteSpace(externalJobId))

        {

            var job = await _store.FindLatestCompletedJobForTrackAsync(trackId, "Suno");

            if (job is null || string.IsNullOrWhiteSpace(job.ExternalJobId)) return null;

            externalJobId = job.ExternalJobId;



            if (string.IsNullOrWhiteSpace(apiKey))

            {

                var resolved = await _providerRouter.ResolveAsync(userId, job.ProviderName, ct);

                apiKey = resolved.ApiKey;

            }

        }



        var timeline = await _sunoTimeline.FetchAsync(externalJobId, apiKey, ct);

        if (timeline is null) return null;



        var (lines, timestamps) = LrcTextHelper.FromSunoTimeline(timeline, parsedLines.Count > 0 ? parsedLines : null);

        if (timestamps.Count == 0) return null;



        if (durationSeconds > 0)

        {

            timestamps = LrcTextHelper.NormalizeTimestampSpan(

                timestamps, durationSeconds, timestamps[0], timestamps[^1]);

        }



        if (timeline.DurationSeconds is > 0 && durationSeconds <= 0)

        {

            durationSeconds = timeline.DurationSeconds.Value;

        }



        return (lines, timestamps);

    }



    private async Task<(IReadOnlyList<LyricContentLine> Lines, IReadOnlyList<double> Timestamps, string Source)>

        BuildWithWhisperAsync(

            Guid trackId,

            IReadOnlyList<LyricContentLine> parsedLines,

            IReadOnlyList<string> singableLines,

            string audioPath,

            double durationSeconds,

            CancellationToken ct)

    {

        try

        {

            var segments = await _whisper.TranscribeAsync(audioPath, ct);

            if (segments.Count > 0)

            {

                if (singableLines.Count > 0)

                {

                    var timestamps = LrcTextHelper.AlignToWhisperSegments(singableLines, segments, durationSeconds);

                    var (windowStart, windowEnd) = LrcTextHelper.ResolveSungWindow(

                        await MusicAudioProbeService.DetectVocalRegionsAsync(audioPath, durationSeconds, _logger, ct),

                        durationSeconds);

                    timestamps = LrcTextHelper.NormalizeTimestampSpan(

                        timestamps, durationSeconds, windowStart, windowEnd);

                    return (parsedLines, timestamps, "whisper-aligned");

                }



                var outputLines = LrcTextHelper.BuildLinesFromWhisper(segments);

                var whisperTimes = LrcTextHelper.WhisperSegmentTimes(segments);

                return (outputLines, whisperTimes, "whisper");

            }

        }

        catch (Exception ex)

        {

            _logger.LogWarning(ex, "Whisper LRC failed for track {TrackId}, falling back", trackId);

        }



        var (fallbackTimes, source) = await BuildFallbackTimestampsAsync(

            singableLines, audioPath, durationSeconds, ct);

        return (EnsureOutputLines(parsedLines, singableLines), fallbackTimes, source);

    }



    private async Task<(IReadOnlyList<double> Timestamps, string Source)> BuildWithLlmOrFallbackAsync(

        Guid userId,

        IReadOnlyList<string> singableLines,

        string audioPath,

        double durationSeconds,

        CancellationToken ct)

    {

        var vocalRegions = await MusicAudioProbeService.DetectVocalRegionsAsync(

            audioPath, durationSeconds, _logger, ct);

        var (windowStart, windowEnd) = LrcTextHelper.ResolveSungWindow(vocalRegions, durationSeconds);



        var llmTimes = await _llmAlign.AlignWithLlmAsync(

            userId, singableLines, durationSeconds, windowStart, windowEnd, ct);

        if (llmTimes is { Count: > 0 })

        {

            var normalized = LrcTextHelper.NormalizeTimestampSpan(

                llmTimes, durationSeconds, windowStart, windowEnd);

            return (normalized, "deepseek-align");

        }



        return await BuildFallbackTimestampsAsync(singableLines, audioPath, durationSeconds, ct);

    }



    private async Task<(IReadOnlyList<double> Timestamps, string Source)> BuildFallbackTimestampsAsync(

        IReadOnlyList<string> singableLines,

        string audioPath,

        double durationSeconds,

        CancellationToken ct)

    {

        if (singableLines.Count == 0)

        {

            return (Array.Empty<double>(), "estimated");

        }



        var vocalRegions = await MusicAudioProbeService.DetectVocalRegionsAsync(

            audioPath, durationSeconds, _logger, ct);

        var (windowStart, windowEnd) = LrcTextHelper.ResolveSungWindow(vocalRegions, durationSeconds);



        IReadOnlyList<double> timestamps;

        string source;



        if (vocalRegions.Count >= 1)

        {

            timestamps = LrcTextHelper.AlignToVocalRegions(singableLines, vocalRegions, durationSeconds);

            source = "vocal-detect";

        }

        else

        {

            timestamps = LrcTextHelper.EstimateTimestampsInWindow(

                singableLines, windowStart, windowEnd, durationSeconds);

            source = "estimated";

        }



        timestamps = LrcTextHelper.NormalizeTimestampSpan(

            timestamps, durationSeconds, windowStart, windowEnd);



        return (timestamps, source);

    }



    private static IReadOnlyList<LyricContentLine> EnsureOutputLines(

        IReadOnlyList<LyricContentLine> parsedLines,

        IReadOnlyList<string> singableLines)

    {

        if (parsedLines.Count > 0) return parsedLines;

        return singableLines.Select(text => new LyricContentLine(text, null, false)).ToList();

    }



    private string ResolveStoragePath(string relativePath)

    {

        if (Path.IsPathRooted(relativePath)) return relativePath;

        return Path.GetFullPath(Path.Combine(ResolveStorageRoot(), relativePath));

    }



    private string ResolveStorageRoot()

    {

        if (Path.IsPathRooted(_options.StorageRoot)) return _options.StorageRoot;

        return Path.GetFullPath(Path.Combine(_environment.ContentRootPath, _options.StorageRoot));

    }

}


