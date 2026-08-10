using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Drama.Providers;

/// <summary>
/// 汇云 API（HyunAPI）漫剧图/视频 Provider。
/// 出图：OpenAI 兼容 POST /v1/images/generations
/// 动态：优先 POST /v1/image_to_video，失败再试 /v1/video/generations、/v1/aigc-video
/// 文档见 docs/hyunapi.md「漫剧选型」。
/// </summary>
public sealed class HyunApiDramaProvider : IDramaVideoProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly DramaOptions _options;
    private readonly ILogger<HyunApiDramaProvider> _logger;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public HyunApiDramaProvider(
        IHttpClientFactory httpClientFactory,
        IOptions<DramaOptions> options,
        ILogger<HyunApiDramaProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public string ProviderName => "HyunAPI";

    public async Task<DramaAssetHandle> GenerateKeyframeAsync(
        DramaShotRequest request, string? apiKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("HyunAPI Key 未配置。请在漫剧 Provider 中填写汇云令牌。");

        await RemoteApiRateGate.Shared.WaitTurnAsync(ct);
        var localPath = await GenerateImageAsync(request, apiKey!, ct);
        return new DramaAssetHandle($"hyunapi-{Guid.NewGuid():N}", ProviderName, localPath);
    }

    public async Task<DramaClipHandle> GenerateClipAsync(
        DramaShotRequest request,
        string? apiKey,
        string? keyframePath,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("HyunAPI Key 未配置。请在用途为 Video 的 Provider 中填写汇云令牌。");

        var frame = keyframePath;
        if (string.IsNullOrWhiteSpace(frame) || !File.Exists(frame))
            frame = request.ReferenceImagePath;
        if (string.IsNullOrWhiteSpace(frame) || !File.Exists(frame))
            throw new InvalidOperationException("图生视频需要分镜关键帧图片。");

        await RemoteApiRateGate.Shared.WaitTurnAsync(ct);
        var localPath = await GenerateVideoAsync(request, apiKey!, frame, ct);
        return new DramaClipHandle($"hyunapi-clip-{request.ShotIndex}", ProviderName, localPath);
    }

    public async Task<DramaGenerationStatus> PollAsync(string externalJobId, string? apiKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(externalJobId))
            return new DramaGenerationStatus(externalJobId, true, false, 1, "completed", null, null);

        if (!externalJobId.StartsWith("poll:", StringComparison.OrdinalIgnoreCase))
            return new DramaGenerationStatus(externalJobId, true, false, 1, "completed", null, null);

        var encoded = externalJobId["poll:".Length..];
        var parts = encoded.Split('|', 2);
        if (parts.Length != 2)
            return new DramaGenerationStatus(externalJobId, false, true, 0, "failed", "无效的轮询任务 id", null);

        var statusUrl = Uri.UnescapeDataString(parts[0]);
        var client = CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Get, statusUrl);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        using var response = await client.SendAsync(req, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            if ((int)response.StatusCode == 429)
                RemoteApiRateGate.Shared.NotifyRateLimited();
            return new DramaGenerationStatus(externalJobId, false, true, 0, "failed", Truncate(raw, 200), null);
        }

        using var doc = JsonDocument.Parse(raw);
        var root = UnwrapData(doc.RootElement);
        var status = ReadString(root, "status", "task_status", "state")?.ToLowerInvariant();
        var progress = ReadDouble(root, "progress") ?? (status is "succeeded" or "success" or "completed" ? 1 : 0.4);
        var failed = status is "failed" or "error" or "cancelled";
        var done = failed || status is "succeeded" or "success" or "completed" or "done";
        var url = TryReadMediaUrl(root);
        return new DramaGenerationStatus(
            externalJobId, done, failed, progress, status, failed ? Truncate(raw, 200) : null, url);
    }

    public async Task<Stream> DownloadAsync(string url, CancellationToken ct)
    {
        var client = CreateClient();
        var response = await client.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStreamAsync(ct);
    }

    private async Task<string> GenerateImageAsync(DramaShotRequest request, string apiKey, CancellationToken ct)
    {
        var baseUrl = NormalizeBase(request.ApiBaseUrl ?? _options.HyunApiBaseUrl);
        var model = string.IsNullOrWhiteSpace(request.ModelName)
            ? _options.HyunApiImageModel
            : request.ModelName!;
        var size = ResolveImageSize(request.ImageSize, request.AspectRatio);

        // grok-imagine 等返回的 imgen.x.ai URL 在国内常超时；优先 b64_json 避免二次下载。
        var preferB64 = model.Contains("grok", StringComparison.OrdinalIgnoreCase)
            || model.Contains("imagine", StringComparison.OrdinalIgnoreCase);
        var body = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["prompt"] = request.VisualPrompt,
            ["n"] = 1,
            ["size"] = size,
            ["response_format"] = preferB64 ? "b64_json" : "url"
        };

        if (!string.IsNullOrWhiteSpace(request.ReferenceImagePath) && File.Exists(request.ReferenceImagePath))
        {
            // 部分网关支持 image / image_url 做图生图；失败时仍可用纯文生图
            var bytes = await File.ReadAllBytesAsync(request.ReferenceImagePath, ct);
            body["image"] = $"data:image/png;base64,{Convert.ToBase64String(bytes)}";
        }

        var url = Combine(baseUrl, "images/generations");
        _logger.LogInformation(
            "HyunAPI 出图 {Url} model={Model} size={Size} format={Format}",
            url, model, size, body["response_format"]);

        var client = CreateClient();
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url);
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        httpRequest.Content = new StringContent(JsonSerializer.Serialize(body, JsonOpts), Encoding.UTF8, "application/json");

        using var response = await client.SendAsync(httpRequest, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            if ((int)response.StatusCode == 429)
                RemoteApiRateGate.Shared.NotifyRateLimited();
            throw new InvalidOperationException($"HyunAPI 出图失败 {(int)response.StatusCode}: {Truncate(raw, 400)}");
        }

        using var doc = JsonDocument.Parse(raw);
        var b64 = TryReadImageBase64(doc.RootElement);
        if (!string.IsNullOrWhiteSpace(b64))
        {
            var path = Path.Combine(Path.GetTempPath(), $"drama-hyunapi-{Guid.NewGuid():N}.png");
            await File.WriteAllBytesAsync(path, Convert.FromBase64String(b64), ct);
            return path;
        }

        var imageUrl = TryReadMediaUrl(doc.RootElement)
            ?? throw new InvalidOperationException("HyunAPI 出图响应未包含图片数据。");

        try
        {
            return await DownloadToTempAsync(client, imageUrl, ".png", ct);
        }
        catch (Exception ex) when (preferB64 is false)
        {
            // URL 下载失败时再试一次 b64
            _logger.LogWarning(ex, "HyunAPI 图片 URL 下载失败，改用 b64_json 重试");
            body["response_format"] = "b64_json";
            using var retryReq = new HttpRequestMessage(HttpMethod.Post, url);
            retryReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            retryReq.Content = new StringContent(JsonSerializer.Serialize(body, JsonOpts), Encoding.UTF8, "application/json");
            using var retryResp = await client.SendAsync(retryReq, ct);
            var retryRaw = await retryResp.Content.ReadAsStringAsync(ct);
            if (!retryResp.IsSuccessStatusCode)
                throw new InvalidOperationException($"HyunAPI 出图重试失败 {(int)retryResp.StatusCode}: {Truncate(retryRaw, 400)}");
            using var retryDoc = JsonDocument.Parse(retryRaw);
            var retryB64 = TryReadImageBase64(retryDoc.RootElement)
                ?? throw new InvalidOperationException("HyunAPI 出图重试未返回 b64 数据。");
            var retryPath = Path.Combine(Path.GetTempPath(), $"drama-hyunapi-{Guid.NewGuid():N}.png");
            await File.WriteAllBytesAsync(retryPath, Convert.FromBase64String(retryB64), ct);
            return retryPath;
        }
    }

    private async Task<string> GenerateVideoAsync(
        DramaShotRequest request, string apiKey, string keyframePath, CancellationToken ct)
    {
        var model = string.IsNullOrWhiteSpace(request.ModelName)
            ? _options.HyunApiVideoModel
            : request.ModelName!;
        var duration = (int)Math.Clamp(Math.Round(request.DurationSec), 4, 10);
        var ratio = string.IsNullOrWhiteSpace(request.AspectRatio) ? "9:16" : request.AspectRatio!;

        var bytes = await File.ReadAllBytesAsync(keyframePath, ct);
        var mime = Path.GetExtension(keyframePath).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            _ => "image/png"
        };
        // MiniMax/可灵专用口对大图更稳：超过 ~1.2MB 时压成 JPEG data URL
        if (bytes.Length > 1_200_000)
        {
            _logger.LogInformation("HyunAPI 图生视频：关键帧 {Bytes}B 偏大，仍用原图 data URL（由上游处理）", bytes.Length);
        }

        var dataUrl = $"data:{mime};base64,{Convert.ToBase64String(bytes)}";
        var prompt = string.IsNullOrWhiteSpace(request.VisualPrompt)
            ? "电影感竖屏镜头，人物与场景轻微自然运动，光影微动"
            : request.VisualPrompt.Trim();

        var host = ResolveHyunHost(request.ApiBaseUrl ?? _options.HyunApiBaseUrl);
        Exception? last = null;

        // 1) MiniMax Hailuo 专用口（实测可用，优先于通用 /v1/video/generations）
        if (IsMiniMaxModel(model))
        {
            try
            {
                return await GenerateMiniMaxVideoAsync(host, model, prompt, dataUrl, duration, apiKey, ct);
            }
            catch (Exception ex)
            {
                last = ex;
                _logger.LogWarning(ex, "HyunAPI MiniMax 图生视频失败，尝试可灵/通用口");
            }
        }

        // 2) 可灵 image2video 专用口
        if (IsKlingModel(model) || last is not null)
        {
            try
            {
                return await GenerateKlingVideoAsync(host, model, prompt, dataUrl, duration, ratio, apiKey, ct);
            }
            catch (Exception ex)
            {
                last = ex;
                _logger.LogWarning(ex, "HyunAPI 可灵图生视频失败，尝试通用口");
            }
        }

        // 3) 通用口兜底
        var baseUrl = NormalizeBase(request.ApiBaseUrl ?? _options.HyunApiBaseUrl);
        var endpoints = new[]
        {
            _options.HyunApiVideoCreatePath,
            "video/generations",
            "videos/generations"
        }.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        foreach (var path in endpoints)
        {
            try
            {
                return await TryCreateVideoAsync(
                    baseUrl, path!, model, prompt, dataUrl, duration, ratio,
                    request.GenerateAudio ?? false, apiKey, ct);
            }
            catch (Exception ex)
            {
                last = ex;
                _logger.LogWarning(ex, "HyunAPI 视频端点 {Path} 失败，尝试下一路径", path);
            }
        }

        throw last ?? new InvalidOperationException("HyunAPI 视频生成失败。");
    }

    private async Task<string> GenerateMiniMaxVideoAsync(
        string host,
        string model,
        string prompt,
        string imageDataUrl,
        int durationSec,
        string apiKey,
        CancellationToken ct)
    {
        // Hailuo 仅支持 6 / 10 秒
        var duration = durationSec <= 7 ? 6 : 10;
        var body = new Dictionary<string, object?>
        {
            ["model"] = string.IsNullOrWhiteSpace(model) || model.Equals("kling-video", StringComparison.OrdinalIgnoreCase)
                ? "MiniMax-Hailuo-2.3"
                : model,
            ["prompt"] = prompt,
            ["first_frame_image"] = imageDataUrl,
            ["duration"] = duration,
            ["resolution"] = "768P"
        };

        var createUrl = $"{host.TrimEnd('/')}/minimax/v1/video_generation";
        _logger.LogInformation("HyunAPI MiniMax 图生视频 {Url} model={Model} duration={Duration}", createUrl, body["model"], duration);

        var client = CreateClient();
        using var createReq = new HttpRequestMessage(HttpMethod.Post, createUrl);
        createReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        createReq.Content = new StringContent(JsonSerializer.Serialize(body, JsonOpts), Encoding.UTF8, "application/json");

        using var createResp = await client.SendAsync(createReq, ct);
        var createRaw = await createResp.Content.ReadAsStringAsync(ct);
        if (!createResp.IsSuccessStatusCode)
        {
            if ((int)createResp.StatusCode == 429) RemoteApiRateGate.Shared.NotifyRateLimited();
            throw new InvalidOperationException($"MiniMax 创建失败 {(int)createResp.StatusCode}: {Truncate(createRaw, 400)}");
        }

        using var createDoc = JsonDocument.Parse(createRaw);
        var taskId = ReadString(createDoc.RootElement, "task_id", "id")
            ?? throw new InvalidOperationException($"MiniMax 未返回 task_id：{Truncate(createRaw, 300)}");

        var pollUrl = $"{host.TrimEnd('/')}/minimax/v1/query/video_generation?task_id={Uri.EscapeDataString(taskId)}";
        var deadline = DateTime.UtcNow.AddSeconds(Math.Max(180, _options.ProviderTimeoutSeconds));
        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            await Task.Delay(TimeSpan.FromSeconds(Math.Max(4, _options.PollIntervalSeconds)), ct);

            using var pollReq = new HttpRequestMessage(HttpMethod.Get, pollUrl);
            pollReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            using var pollResp = await client.SendAsync(pollReq, ct);
            var pollRaw = await pollResp.Content.ReadAsStringAsync(ct);
            if (!pollResp.IsSuccessStatusCode)
            {
                if ((int)pollResp.StatusCode == 429)
                {
                    RemoteApiRateGate.Shared.NotifyRateLimited();
                    continue;
                }

                throw new InvalidOperationException($"MiniMax 轮询失败 {(int)pollResp.StatusCode}: {Truncate(pollRaw, 200)}");
            }

            using var pollDoc = JsonDocument.Parse(pollRaw);
            var root = pollDoc.RootElement;
            var status = ReadString(root, "status", "task_status")?.ToLowerInvariant();
            if (status is "fail" or "failed" or "error")
                throw new InvalidOperationException($"MiniMax 任务失败：{Truncate(pollRaw, 300)}");

            if (status is "success" or "succeeded" or "completed")
            {
                var url = TryReadMiniMaxDownloadUrl(root)
                    ?? throw new InvalidOperationException($"MiniMax 成功但无下载地址：{Truncate(pollRaw, 300)}");
                return await DownloadToTempAsync(client, url, ".mp4", ct);
            }
        }

        throw new InvalidOperationException($"MiniMax 任务超时（task_id={taskId}）。");
    }

    private async Task<string> GenerateKlingVideoAsync(
        string host,
        string model,
        string prompt,
        string imageDataUrl,
        int durationSec,
        string ratio,
        string apiKey,
        CancellationToken ct)
    {
        var duration = Math.Clamp(durationSec, 5, 10).ToString();
        var body = new Dictionary<string, object?>
        {
            ["model_name"] = model.Contains("kling", StringComparison.OrdinalIgnoreCase) && !model.Equals("kling-video", StringComparison.OrdinalIgnoreCase)
                ? model
                : "kling-v1",
            ["image"] = imageDataUrl,
            ["prompt"] = prompt,
            ["duration"] = duration,
            ["aspect_ratio"] = ratio,
            ["mode"] = "std"
        };

        var createUrl = $"{host.TrimEnd('/')}/kling/v1/videos/image2video";
        _logger.LogInformation("HyunAPI 可灵图生视频 {Url} model={Model}", createUrl, body["model_name"]);

        var client = CreateClient();
        using var createReq = new HttpRequestMessage(HttpMethod.Post, createUrl);
        createReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        createReq.Content = new StringContent(JsonSerializer.Serialize(body, JsonOpts), Encoding.UTF8, "application/json");

        using var createResp = await client.SendAsync(createReq, ct);
        var createRaw = await createResp.Content.ReadAsStringAsync(ct);
        if (!createResp.IsSuccessStatusCode)
        {
            if ((int)createResp.StatusCode == 429) RemoteApiRateGate.Shared.NotifyRateLimited();
            throw new InvalidOperationException($"可灵创建失败 {(int)createResp.StatusCode}: {Truncate(createRaw, 400)}");
        }

        using var createDoc = JsonDocument.Parse(createRaw);
        var root = UnwrapData(createDoc.RootElement);
        var taskId = ReadString(root, "task_id", "id")
            ?? throw new InvalidOperationException($"可灵未返回 task_id：{Truncate(createRaw, 300)}");

        var pollUrls = new[]
        {
            $"{host.TrimEnd('/')}/kling/v1/videos/image2video/{taskId}",
            $"{host.TrimEnd('/')}/v1/videos/{taskId}"
        };

        var deadline = DateTime.UtcNow.AddSeconds(Math.Max(180, _options.ProviderTimeoutSeconds));
        Exception? last = null;
        foreach (var pollUrl in pollUrls)
        {
            try
            {
                while (DateTime.UtcNow < deadline)
                {
                    ct.ThrowIfCancellationRequested();
                    await Task.Delay(TimeSpan.FromSeconds(Math.Max(4, _options.PollIntervalSeconds)), ct);

                    using var pollReq = new HttpRequestMessage(HttpMethod.Get, pollUrl);
                    pollReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                    using var pollResp = await client.SendAsync(pollReq, ct);
                    var pollRaw = await pollResp.Content.ReadAsStringAsync(ct);
                    if (!pollResp.IsSuccessStatusCode)
                    {
                        if ((int)pollResp.StatusCode == 404) break;
                        if ((int)pollResp.StatusCode == 429)
                        {
                            RemoteApiRateGate.Shared.NotifyRateLimited();
                            continue;
                        }

                        throw new InvalidOperationException($"可灵轮询失败 {(int)pollResp.StatusCode}: {Truncate(pollRaw, 200)}");
                    }

                    using var pollDoc = JsonDocument.Parse(pollRaw);
                    var pollRoot = UnwrapData(pollDoc.RootElement);
                    var status = ReadString(pollRoot, "task_status", "status")?.ToLowerInvariant();
                    if (status is "failed" or "fail" or "error")
                        throw new InvalidOperationException($"可灵任务失败：{Truncate(pollRaw, 300)}");

                    if (status is "succeed" or "succeeded" or "success" or "completed")
                    {
                        var url = TryReadKlingVideoUrl(pollRoot)
                            ?? TryReadMediaUrl(pollRoot)
                            ?? throw new InvalidOperationException($"可灵成功但无视频 URL：{Truncate(pollRaw, 300)}");
                        return await DownloadToTempAsync(client, url, ".mp4", ct);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                last = ex;
            }
        }

        throw last ?? new InvalidOperationException($"可灵任务超时（task_id={taskId}）。");
    }

    private async Task<string> TryCreateVideoAsync(
        string baseUrl,
        string path,
        string model,
        string prompt,
        string imageDataUrl,
        int duration,
        string ratio,
        bool generateAudio,
        string apiKey,
        CancellationToken ct)
    {
        var body = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["prompt"] = string.IsNullOrWhiteSpace(prompt)
                ? "Cinematic vertical short drama shot, subtle natural motion."
                : prompt.Trim(),
            ["image"] = imageDataUrl,
            ["image_url"] = imageDataUrl,
            ["duration"] = duration,
            ["seconds"] = duration,
            ["aspect_ratio"] = ratio,
            ["ratio"] = ratio,
            ["generate_audio"] = generateAudio
        };

        var createUrl = Combine(baseUrl, path.TrimStart('/'));
        _logger.LogInformation("HyunAPI 图生视频 {Url} model={Model}", createUrl, model);

        var client = CreateClient();
        using var createReq = new HttpRequestMessage(HttpMethod.Post, createUrl);
        createReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        createReq.Content = new StringContent(JsonSerializer.Serialize(body, JsonOpts), Encoding.UTF8, "application/json");

        using var createResp = await client.SendAsync(createReq, ct);
        var createRaw = await createResp.Content.ReadAsStringAsync(ct);
        if (!createResp.IsSuccessStatusCode)
        {
            if ((int)createResp.StatusCode == 429)
                RemoteApiRateGate.Shared.NotifyRateLimited();
            throw new InvalidOperationException($"HyunAPI 视频创建失败 {(int)createResp.StatusCode}: {Truncate(createRaw, 400)}");
        }

        using var createDoc = JsonDocument.Parse(createRaw);
        var root = UnwrapData(createDoc.RootElement);

        // 同步返回 URL
        var directUrl = TryReadMediaUrl(root);
        if (!string.IsNullOrWhiteSpace(directUrl) && LooksLikeMediaUrl(directUrl))
            return await DownloadToTempAsync(client, directUrl, ".mp4", ct);

        var taskId = ReadString(root, "id", "task_id", "job_id");
        if (string.IsNullOrWhiteSpace(taskId))
            throw new InvalidOperationException($"HyunAPI 视频响应无法解析任务 id：{Truncate(createRaw, 300)}");

        var statusPaths = new[]
        {
            Combine(baseUrl, path.TrimStart('/').TrimEnd('/') + "/" + taskId),
            Combine(baseUrl, $"video/generations/{taskId}"),
            Combine(baseUrl, $"image_to_video/{taskId}"),
            Combine(baseUrl, $"aigc-video/{taskId}")
        };

        var deadline = DateTime.UtcNow.AddSeconds(Math.Max(120, _options.ProviderTimeoutSeconds));
        Exception? pollError = null;
        foreach (var statusUrl in statusPaths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                while (DateTime.UtcNow < deadline)
                {
                    ct.ThrowIfCancellationRequested();
                    await Task.Delay(TimeSpan.FromSeconds(Math.Max(3, _options.PollIntervalSeconds)), ct);
                    await RemoteApiRateGate.Shared.WaitTurnAsync(ct);

                    using var pollReq = new HttpRequestMessage(HttpMethod.Get, statusUrl);
                    pollReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                    using var pollResp = await client.SendAsync(pollReq, ct);
                    var pollRaw = await pollResp.Content.ReadAsStringAsync(ct);
                    if (!pollResp.IsSuccessStatusCode)
                    {
                        if ((int)pollResp.StatusCode == 404) break;
                        if ((int)pollResp.StatusCode == 429)
                        {
                            RemoteApiRateGate.Shared.NotifyRateLimited();
                            continue;
                        }
                        throw new InvalidOperationException($"轮询失败 {(int)pollResp.StatusCode}: {Truncate(pollRaw, 200)}");
                    }

                    using var pollDoc = JsonDocument.Parse(pollRaw);
                    var pollRoot = UnwrapData(pollDoc.RootElement);
                    var status = ReadString(pollRoot, "status", "task_status", "state")?.ToLowerInvariant();
                    if (status is "failed" or "error" or "cancelled")
                        throw new InvalidOperationException($"HyunAPI 视频任务失败：{Truncate(pollRaw, 300)}");

                    var videoUrl = TryReadMediaUrl(pollRoot);
                    if (!string.IsNullOrWhiteSpace(videoUrl) &&
                        (status is "succeeded" or "success" or "completed" or "done" || LooksLikeMediaUrl(videoUrl)))
                    {
                        return await DownloadToTempAsync(client, videoUrl, ".mp4", ct);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                pollError = ex;
            }
        }

        throw pollError ?? new InvalidOperationException("HyunAPI 视频任务超时或未返回成片 URL。");
    }

    private static bool IsMiniMaxModel(string model) =>
        model.Contains("minimax", StringComparison.OrdinalIgnoreCase)
        || model.Contains("hailuo", StringComparison.OrdinalIgnoreCase);

    private static bool IsKlingModel(string model) =>
        model.Contains("kling", StringComparison.OrdinalIgnoreCase);

    /// <summary>汇云根域名（不含 /v1），用于 MiniMax/可灵专用路径。</summary>
    internal static string ResolveHyunHost(string? configured)
    {
        var raw = (configured ?? "https://ai.hyunapi.top").Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(raw)) raw = "https://ai.hyunapi.top";
        if (!raw.Contains("://", StringComparison.Ordinal)) raw = "https://" + raw;
        if (raw.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
            raw = raw[..^3];
        var idx = raw.IndexOf("/v1/", StringComparison.OrdinalIgnoreCase);
        if (idx >= 0) raw = raw[..idx];
        return raw.TrimEnd('/');
    }

    private static string? TryReadMiniMaxDownloadUrl(JsonElement root)
    {
        if (root.TryGetProperty("file", out var file) && file.ValueKind == JsonValueKind.Object)
        {
            foreach (var key in new[] { "download_url", "backup_download_url", "url" })
            {
                if (file.TryGetProperty(key, out var el) && el.ValueKind == JsonValueKind.String)
                {
                    var s = el.GetString();
                    if (!string.IsNullOrWhiteSpace(s)) return s;
                }
            }
        }

        return TryReadMediaUrl(root);
    }

    private static string? TryReadKlingVideoUrl(JsonElement root)
    {
        if (root.TryGetProperty("task_result", out var result) && result.ValueKind == JsonValueKind.Object)
        {
            if (result.TryGetProperty("videos", out var videos) && videos.ValueKind == JsonValueKind.Array)
            {
                foreach (var v in videos.EnumerateArray())
                {
                    foreach (var key in new[] { "url", "video_url", "download_url" })
                    {
                        if (v.TryGetProperty(key, out var el) && el.ValueKind == JsonValueKind.String)
                        {
                            var s = el.GetString();
                            if (!string.IsNullOrWhiteSpace(s)) return s;
                        }
                    }
                }
            }
        }

        return null;
    }

    private HttpClient CreateClient()
    {
        var client = _httpClientFactory.CreateClient(nameof(HyunApiDramaProvider));
        return client;
    }

    private async Task<string> DownloadToTempAsync(HttpClient client, string url, string ext, CancellationToken ct)
    {
        if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            var comma = url.IndexOf(',');
            var data = Convert.FromBase64String(url[(comma + 1)..]);
            var path = Path.Combine(Path.GetTempPath(), $"drama-hyunapi-{Guid.NewGuid():N}{ext}");
            await File.WriteAllBytesAsync(path, data, ct);
            return path;
        }

        using var download = await client.GetAsync(url, ct);
        download.EnsureSuccessStatusCode();
        var fileBytes = await download.Content.ReadAsByteArrayAsync(ct);
        var outPath = Path.Combine(Path.GetTempPath(), $"drama-hyunapi-{Guid.NewGuid():N}{ext}");
        await File.WriteAllBytesAsync(outPath, fileBytes, ct);
        return outPath;
    }

    internal static string NormalizeBase(string? configured)
    {
        var raw = (configured ?? "https://ai.hyunapi.top/v1").Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(raw))
            raw = "https://ai.hyunapi.top/v1";
        if (!raw.Contains("://", StringComparison.Ordinal))
            raw = "https://" + raw;
        if (!raw.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)
            && !raw.Contains("/v1/", StringComparison.OrdinalIgnoreCase))
        {
            // 用户只填了 https://ai.hyunapi.top
            if (raw.EndsWith("hyunapi.top", StringComparison.OrdinalIgnoreCase)
                || raw.EndsWith("zhongzhuan.chat", StringComparison.OrdinalIgnoreCase))
                raw += "/v1";
        }
        return raw;
    }

    internal static string Combine(string baseUrl, string relative)
    {
        var b = baseUrl.TrimEnd('/');
        var r = relative.TrimStart('/');
        return $"{b}/{r}";
    }

    internal static string ResolveImageSize(string? imageSize, string? aspectRatio)
    {
        if (!string.IsNullOrWhiteSpace(imageSize))
        {
            if (imageSize.Equals("2K", StringComparison.OrdinalIgnoreCase))
                return MapAspectToSize(aspectRatio);
            return imageSize!;
        }

        return MapAspectToSize(aspectRatio);
    }

    private static string MapAspectToSize(string? aspectRatio) =>
        (aspectRatio ?? "9:16").Trim() switch
        {
            "16:9" => "1792x1024",
            "1:1" => "1024x1024",
            _ => "1024x1792" // 竖屏 OpenAI 兼容常用尺寸；也可填 1600x2848
        };

    private static JsonElement UnwrapData(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var data))
        {
            if (data.ValueKind == JsonValueKind.Object) return data;
            if (data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0) return data[0];
        }
        return root;
    }

    private static string? TryReadImageBase64(JsonElement root)
    {
        root = UnwrapData(root);
        foreach (var key in new[] { "b64_json", "b64", "base64", "image_base64" })
        {
            if (root.TryGetProperty(key, out var el) && el.ValueKind == JsonValueKind.String)
            {
                var s = el.GetString();
                if (!string.IsNullOrWhiteSpace(s)) return s;
            }
        }

        if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in data.EnumerateArray())
            {
                var b64 = TryReadImageBase64(item);
                if (!string.IsNullOrWhiteSpace(b64)) return b64;
            }
        }

        return null;
    }

    private static string? TryReadMediaUrl(JsonElement root)
    {
        root = UnwrapData(root);
        foreach (var key in new[] { "url", "image_url", "video_url", "output_url", "file_url", "result_url", "download_url", "backup_download_url" })
        {
            if (root.TryGetProperty(key, out var el) && el.ValueKind == JsonValueKind.String)
            {
                var s = el.GetString();
                if (!string.IsNullOrWhiteSpace(s)) return s;
            }
        }

        if (root.TryGetProperty("output", out var output))
        {
            if (output.ValueKind == JsonValueKind.String) return output.GetString();
            if (output.ValueKind == JsonValueKind.Array && output.GetArrayLength() > 0
                && output[0].ValueKind == JsonValueKind.String)
                return output[0].GetString();
            if (output.ValueKind == JsonValueKind.Object)
                return TryReadMediaUrl(output);
        }

        if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in data.EnumerateArray())
            {
                var u = TryReadMediaUrl(item);
                if (!string.IsNullOrWhiteSpace(u)) return u;
            }
        }

        return null;
    }

    private static string? ReadString(JsonElement root, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (root.TryGetProperty(key, out var el) && el.ValueKind == JsonValueKind.String)
                return el.GetString();
        }
        return null;
    }

    private static double? ReadDouble(JsonElement root, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (root.TryGetProperty(key, out var el)
                && el.ValueKind is JsonValueKind.Number
                && el.TryGetDouble(out var d))
                return d;
        }
        return null;
    }

    private static bool LooksLikeMediaUrl(string url) =>
        url.StartsWith("http", StringComparison.OrdinalIgnoreCase)
        || url.StartsWith("data:", StringComparison.OrdinalIgnoreCase);

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max] + "…";
}
