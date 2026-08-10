using CyberTranslator.Core.Llm;
using CyberTranslator.Infrastructure.Abstractions;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Drama;

/// <summary>TTS：优先 HyunAPI OpenAI 兼容 /v1/audio/speech，其次 Windows 系统语音；不再静音假成功。</summary>
public interface IDramaTtsService
{
    Task<string?> SynthesizeAsync(
        Guid userId,
        string text,
        string? voiceHint,
        string outputDirectory,
        int index,
        CancellationToken ct);
}

public sealed class DramaTtsService : IDramaTtsService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly DramaOptions _options;
    private readonly IDramaStore _dramaStore;
    private readonly IModelProviderStore _modelProviders;
    private readonly ILogger<DramaTtsService> _logger;

    public DramaTtsService(
        IHttpClientFactory httpClientFactory,
        IOptions<DramaOptions> options,
        IDramaStore dramaStore,
        IModelProviderStore modelProviders,
        ILogger<DramaTtsService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _dramaStore = dramaStore;
        _modelProviders = modelProviders;
        _logger = logger;
    }

    public async Task<string?> SynthesizeAsync(
        Guid userId,
        string text,
        string? voiceHint,
        string outputDirectory,
        int index,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        Directory.CreateDirectory(outputDirectory);
        var path = Path.Combine(outputDirectory, $"tts_{index:000}.wav");
        var input = text.Trim();
        if (input.Length > 4000)
            input = input[..4000];

        var (apiKey, baseUrl) = await ResolveHyunApiCredentialsAsync(userId, ct);
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            try
            {
                await RemoteApiRateGate.Shared.WaitTurnAsync(ct);
                if (await TryHyunApiSpeechAsync(apiKey!, baseUrl, input, voiceHint, path, ct))
                    return path;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "HyunAPI TTS failed for shot {Index}", index);
            }
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            try
            {
                if (await TryWindowsSpeechAsync(input, voiceHint, path, ct))
                    return path;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Windows TTS failed for shot {Index}", index);
            }
        }

        throw new InvalidOperationException(
            "TTS 配音失败：未配置可用的 HyunAPI 令牌，且本机系统语音不可用。" +
            "请在「漫剧 Provider」填写汇云 Key，或在「AI 模型配置」配置 HyunAPI 写作模型。");
    }

    private async Task<(string? ApiKey, string BaseUrl)> ResolveHyunApiCredentialsAsync(
        Guid userId, CancellationToken ct)
    {
        foreach (var purpose in new[] { DramaProviderPurpose.Image, DramaProviderPurpose.Video })
        {
            var entity = await _dramaStore.GetActiveProviderAsync(userId, "HyunAPI", purpose);
            if (entity is null)
                entity = await _dramaStore.GetActiveProviderAsync(userId, "汇云", purpose);
            if (!string.IsNullOrWhiteSpace(entity?.ApiKey))
            {
                var baseUrl = string.IsNullOrWhiteSpace(entity.ApiBaseUrl)
                    ? _options.HyunApiBaseUrl
                    : entity.ApiBaseUrl!;
                return (entity.ApiKey, baseUrl);
            }
        }

        foreach (var purpose in new[] { ModelPurpose.Writing, ModelPurpose.Drama, ModelPurpose.DramaScript })
        {
            try
            {
                var remote = await _modelProviders.GetActiveAsync(userId, purpose, ct);
                if (remote is null || string.IsNullOrWhiteSpace(remote.ApiKey)) continue;
                var isHyun = remote.ProviderName.Contains("Hyun", StringComparison.OrdinalIgnoreCase)
                    || remote.ProviderName.Contains("汇云", StringComparison.OrdinalIgnoreCase)
                    || remote.ApiBaseUrl.Contains("hyunapi", StringComparison.OrdinalIgnoreCase);
                if (!isHyun) continue;
                return (remote.ApiKey, string.IsNullOrWhiteSpace(remote.ApiBaseUrl)
                    ? _options.HyunApiBaseUrl
                    : remote.ApiBaseUrl);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Resolve model provider {Purpose} for TTS skipped", purpose);
            }
        }

        return (null, _options.HyunApiBaseUrl);
    }

    private async Task<bool> TryHyunApiSpeechAsync(
        string apiKey,
        string baseUrl,
        string text,
        string? voiceHint,
        string outputPath,
        CancellationToken ct)
    {
        var root = baseUrl.Trim().TrimEnd('/');
        if (!root.Contains("/v1", StringComparison.OrdinalIgnoreCase))
            root += "/v1";

        var url = $"{root}/audio/speech";
        var voice = MapVoice(voiceHint) ?? _options.HyunApiTtsVoice;
        var body = new Dictionary<string, object?>
        {
            ["model"] = string.IsNullOrWhiteSpace(_options.HyunApiTtsModel)
                ? "tts-1"
                : _options.HyunApiTtsModel,
            ["input"] = text,
            ["voice"] = voice,
            ["response_format"] = "wav"
        };

        var client = _httpClientFactory.CreateClient(nameof(DramaTtsService));
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        _logger.LogInformation("HyunAPI TTS {Url} model={Model} voice={Voice}", url, body["model"], voice);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException(
                $"HyunAPI TTS 失败 {(int)response.StatusCode}: {Truncate(err, 300)}");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        await using var fs = File.Create(outputPath);
        await stream.CopyToAsync(fs, ct);
        return File.Exists(outputPath) && new FileInfo(outputPath).Length > 44;
    }

    private static string? MapVoice(string? voiceHint)
    {
        if (string.IsNullOrWhiteSpace(voiceHint)) return null;
        var h = voiceHint.Trim().ToLowerInvariant();
        if (h is "alloy" or "echo" or "fable" or "onyx" or "nova" or "shimmer"
            or "ash" or "coral" or "sage")
            return h;
        if (h.Contains('女') || h.Contains("female") || h.Contains("nova") || h.Contains("柔"))
            return "nova";
        if (h.Contains('男') || h.Contains("male") || h.Contains("onyx") || h.Contains("沉"))
            return "onyx";
        return null;
    }

    private static async Task<bool> TryWindowsSpeechAsync(
        string text, string? voiceHint, string outputPath, CancellationToken ct)
    {
        var scriptPath = Path.Combine(Path.GetTempPath(), $"drama-tts-{Guid.NewGuid():N}.ps1");
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("$ErrorActionPreference = 'Stop'");
            sb.AppendLine("Add-Type -AssemblyName System.Speech");
            sb.AppendLine("$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer");
            if (!string.IsNullOrWhiteSpace(voiceHint))
            {
                sb.AppendLine("$hint = @'");
                sb.AppendLine(voiceHint.Replace("'", string.Empty));
                sb.AppendLine("'@");
                sb.AppendLine("$voices = $synth.GetInstalledVoices() | ForEach-Object { $_.VoiceInfo }");
                sb.AppendLine("$match = $voices | Where-Object { $_.Name -like \"*$hint*\" } | Select-Object -First 1");
                sb.AppendLine("if ($match) { $synth.SelectVoice($match.Name) }");
            }

            sb.AppendLine("$out = @'");
            sb.AppendLine(outputPath);
            sb.AppendLine("'@");
            sb.AppendLine("$text = @'");
            sb.AppendLine(text.Replace("'", "′"));
            sb.AppendLine("'@");
            sb.AppendLine("$synth.SetOutputToWaveFile($out.Trim())");
            sb.AppendLine("$synth.Speak($text.Trim())");
            sb.AppendLine("$synth.Dispose()");

            await File.WriteAllTextAsync(scriptPath, sb.ToString(), Encoding.UTF8, ct);

            var psi = new ProcessStartInfo
            {
                FileName = "powershell",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\"",
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi);
            if (proc is null) return false;
            await proc.WaitForExitAsync(ct);
            return proc.ExitCode == 0 && File.Exists(outputPath) && new FileInfo(outputPath).Length > 44;
        }
        finally
        {
            try { File.Delete(scriptPath); } catch { /* ignore */ }
        }
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max] + "…";
}
