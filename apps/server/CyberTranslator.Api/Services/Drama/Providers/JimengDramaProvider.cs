using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Drama.Providers;

/// <summary>
/// 即梦（火山引擎 Ark / Seedream）文生图与图生图 Provider。
/// 正确端点：POST https://ark.cn-beijing.volces.com/api/v3/images/generations
/// （注意：/api/v3/responses 是多模态对话，不是出图接口。）
/// </summary>
public sealed class JimengDramaProvider : IDramaVideoProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly DramaOptions _options;
    private readonly ILogger<JimengDramaProvider> _logger;

    public JimengDramaProvider(
        IHttpClientFactory httpClientFactory,
        IOptions<DramaOptions> options,
        ILogger<JimengDramaProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public string ProviderName => "Jimeng";

    public async Task<DramaAssetHandle> GenerateKeyframeAsync(DramaShotRequest request, string? apiKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(
                "即梦 API Key 未配置。请在「漫剧 Provider」中填写 Key，勿依赖 Demo 占位图。");
        }

        var localPath = await GenerateImageAsync(request, apiKey, ct);
        return new DramaAssetHandle($"jimeng-{Guid.NewGuid():N}", ProviderName, localPath);
    }

    public async Task<DramaClipHandle> GenerateClipAsync(
        DramaShotRequest request,
        string? apiKey,
        string? keyframePath,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("即梦视频模型 API Key 未配置。请在用途为 Video 的 Provider 中填写 Key。");
        }

        var frame = keyframePath;
        if (string.IsNullOrWhiteSpace(frame) || !File.Exists(frame))
        {
            frame = request.ReferenceImagePath;
        }

        if (string.IsNullOrWhiteSpace(frame) || !File.Exists(frame))
        {
            throw new InvalidOperationException("图生视频需要分镜关键帧图片。");
        }

        var localPath = await GenerateVideoAsync(request, apiKey, frame, ct);
        return new DramaClipHandle($"jimeng-clip-{request.ShotIndex}", ProviderName, localPath);
    }

    public async Task<DramaGenerationStatus> PollAsync(string externalJobId, string? apiKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(externalJobId))
        {
            return new DramaGenerationStatus(externalJobId, true, false, 1, "completed", null, null);
        }

        try
        {
            var statusUrl = ResolveVideoTaskUrl(_options.JimengApiBaseUrl, externalJobId);
            var client = _httpClientFactory.CreateClient(nameof(JimengDramaProvider));
            using var req = new HttpRequestMessage(HttpMethod.Get, statusUrl);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            using var response = await client.SendAsync(req, ct);
            var raw = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                return new DramaGenerationStatus(externalJobId, false, true, 0, "failed", Truncate(raw, 200), null);
            }

            using var doc = JsonDocument.Parse(raw);
            var status = doc.RootElement.TryGetProperty("status", out var st) ? st.GetString() : null;
            var done = string.Equals(status, "succeeded", StringComparison.OrdinalIgnoreCase)
                       || string.Equals(status, "success", StringComparison.OrdinalIgnoreCase);
            var failed = string.Equals(status, "failed", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(status, "cancelled", StringComparison.OrdinalIgnoreCase);
            var url = TryReadVideoUrl(doc.RootElement);
            return new DramaGenerationStatus(externalJobId, done, failed, done ? 1 : 0.5, status, null, url);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Poll Jimeng video task {Id} failed", externalJobId);
            return new DramaGenerationStatus(externalJobId, false, true, 0, "failed", ex.Message, null);
        }
    }

    public async Task<Stream> DownloadAsync(string url, CancellationToken ct)
    {
        if (File.Exists(url))
        {
            return File.OpenRead(url);
        }

        var client = _httpClientFactory.CreateClient(nameof(JimengDramaProvider));
        var response = await client.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        return new MemoryStream(bytes);
    }

    private async Task<string> GenerateImageAsync(DramaShotRequest request, string apiKey, CancellationToken ct)
    {
        var endpoint = ResolveImageGenerationsUrl(request.ApiBaseUrl ?? _options.JimengApiBaseUrl);
        var model = string.IsNullOrWhiteSpace(request.ModelName)
            ? _options.JimengImageModel
            : request.ModelName;

        _logger.LogInformation("Jimeng 出图请求 {Endpoint} model={Model}", endpoint, model);

        var client = _httpClientFactory.CreateClient(nameof(JimengDramaProvider));
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint);
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        if (!string.IsNullOrWhiteSpace(request.ApiSecret))
        {
            httpRequest.Headers.TryAddWithoutValidation("X-Api-Secret", request.ApiSecret);
        }

        var body = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["prompt"] = request.VisualPrompt,
            // Seedream 5.x 总像素需 ≥ 约 2560×1440；720x1280 过小会被拒。
            // 竖屏 9:16 官方推荐 2K 档：1600x2848
            ["size"] = string.IsNullOrWhiteSpace(request.ImageSize)
                ? ResolveImageSize(model)
                : request.ImageSize!,
            ["response_format"] = "url",
            ["stream"] = false,
            ["watermark"] = false,
            // 降低画面乱入文字概率（部分模型会读 negative_prompt）
            ["negative_prompt"] =
                "text, letters, Chinese characters, watermark, logo, subtitle, caption, UI, poster text, signage"
        };

        // Seedream 5 文档未保证 seed；仅对明确支持的旧型号附带
        if (request.Seed.HasValue && !model.Contains("seedream-5", StringComparison.OrdinalIgnoreCase)
            && !model.Contains("seedream-4", StringComparison.OrdinalIgnoreCase))
        {
            body["seed"] = request.Seed.Value;
        }

        if (!string.IsNullOrWhiteSpace(request.ReferenceImagePath) && File.Exists(request.ReferenceImagePath))
        {
            var bytes = await File.ReadAllBytesAsync(request.ReferenceImagePath, ct);
            var b64 = Convert.ToBase64String(bytes);
            body["image"] = $"data:image/png;base64,{b64}";
        }

        httpRequest.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(httpRequest, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Jimeng API {(int)response.StatusCode}: {Truncate(raw, 400)}");
        }

        using var doc = JsonDocument.Parse(raw);
        var url = TryReadImageUrl(doc.RootElement);
        if (string.IsNullOrWhiteSpace(url) && TryReadB64(doc.RootElement, out var imageBytes))
        {
            var path = Path.Combine(Path.GetTempPath(), $"drama-jimeng-{Guid.NewGuid():N}.png");
            await File.WriteAllBytesAsync(path, imageBytes!, ct);
            return path;
        }

        if (string.IsNullOrWhiteSpace(url))
        {
            throw new InvalidOperationException("Jimeng 响应未包含图片 URL。");
        }

        if (url.StartsWith("data:image", StringComparison.OrdinalIgnoreCase))
        {
            var comma = url.IndexOf(',');
            var data = Convert.FromBase64String(url[(comma + 1)..]);
            var path = Path.Combine(Path.GetTempPath(), $"drama-jimeng-{Guid.NewGuid():N}.png");
            await File.WriteAllBytesAsync(path, data, ct);
            return path;
        }

        using var download = await client.GetAsync(url, ct);
        download.EnsureSuccessStatusCode();
        var fileBytes = await download.Content.ReadAsByteArrayAsync(ct);
        var outPath = Path.Combine(Path.GetTempPath(), $"drama-jimeng-{Guid.NewGuid():N}.png");
        await File.WriteAllBytesAsync(outPath, fileBytes, ct);
        return outPath;
    }

    /// <summary>
    /// 归一化出图 URL，避免把 /api/v3/responses 再拼一层 /api/v3/images/generations。
    /// </summary>
    internal static string ResolveImageGenerationsUrl(string? configured)
    {
        var raw = (configured ?? "https://ark.cn-beijing.volces.com").Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(raw))
        {
            raw = "https://ark.cn-beijing.volces.com";
        }

        // 已是完整出图端点
        if (raw.EndsWith("/api/v3/images/generations", StringComparison.OrdinalIgnoreCase))
        {
            return raw;
        }

        // 用户误填了 Responses（多模态对话）端点 → 改回 host + 出图路径
        if (raw.Contains("/api/v3/responses", StringComparison.OrdinalIgnoreCase)
            || raw.EndsWith("/api/v3", StringComparison.OrdinalIgnoreCase))
        {
            var uri = new Uri(raw.Contains("://", StringComparison.Ordinal) ? raw : $"https://{raw}");
            return $"{uri.Scheme}://{uri.Authority}/api/v3/images/generations";
        }

        // 仅 host 或自定义网关根
        return $"{raw}/api/v3/images/generations";
    }

    /// <summary>按型号选择官方可接受的尺寸；竖屏漫剧默认 9:16。</summary>
    internal static string ResolveImageSize(string? model)
    {
        // Seedream 4/5：档位 2K/3K，或精确像素（总像素需达标）。竖屏 9:16 → 1600x2848
        if (string.IsNullOrWhiteSpace(model)
            || model.Contains("seedream", StringComparison.OrdinalIgnoreCase))
        {
            return "1600x2848";
        }

        return "1600x2848";
    }

    private static string? TryReadImageUrl(JsonElement root)
    {
        if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in data.EnumerateArray())
            {
                if (item.TryGetProperty("url", out var urlEl) && urlEl.ValueKind == JsonValueKind.String)
                {
                    return urlEl.GetString();
                }

                if (item.TryGetProperty("b64_json", out var b64El) && b64El.ValueKind == JsonValueKind.String)
                {
                    return $"data:image/png;base64,{b64El.GetString()}";
                }
            }
        }

        if (root.TryGetProperty("url", out var topUrl) && topUrl.ValueKind == JsonValueKind.String)
        {
            return topUrl.GetString();
        }

        return null;
    }

    private static bool TryReadB64(JsonElement root, out byte[]? bytes)
    {
        bytes = null;
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) return false;
        foreach (var item in data.EnumerateArray())
        {
            if (item.TryGetProperty("b64_json", out var b64) && b64.ValueKind == JsonValueKind.String)
            {
                bytes = Convert.FromBase64String(b64.GetString()!);
                return true;
            }
        }

        return false;
    }

    private async Task<string> GenerateVideoAsync(
        DramaShotRequest request,
        string apiKey,
        string keyframePath,
        CancellationToken ct)
    {
        var createUrl = ResolveVideoTasksUrl(request.ApiBaseUrl ?? _options.JimengApiBaseUrl);
        var model = string.IsNullOrWhiteSpace(request.ModelName)
            ? _options.JimengVideoModel
            : request.ModelName!;

        // Seed 2.x Pro/Turbo 是文本模型，不能走 contents/generations/tasks
        if (LooksLikeNonVideoModel(model))
        {
            throw new InvalidOperationException(
                $"模型「{model}」不是视频生成模型。请在用途 Video 的 Provider 中填写 Seedance 接入点（如 doubao-seedance-1-5-pro-… / doubao-seedance-2-0-…），不要填 doubao-seed-2-1-pro。");
        }

        var duration = (int)Math.Clamp(Math.Round(request.DurationSec), 4, 10);
        var promptText = string.IsNullOrWhiteSpace(request.VisualPrompt)
            ? "Cinematic vertical short drama shot, subtle natural motion."
            : request.VisualPrompt.Trim();

        var bytes = await File.ReadAllBytesAsync(keyframePath, ct);
        var mime = Path.GetExtension(keyframePath).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            _ => "image/png"
        };
        var dataUrl = $"data:{mime};base64,{Convert.ToBase64String(bytes)}";

        // 官方推荐：duration/ratio/watermark 用顶层字段；image 作首帧
        var body = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["content"] = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["type"] = "text",
                    ["text"] = promptText
                },
                new Dictionary<string, object?>
                {
                    ["type"] = "image_url",
                    ["image_url"] = new Dictionary<string, object?> { ["url"] = dataUrl }
                }
            },
            ["ratio"] = string.IsNullOrWhiteSpace(request.AspectRatio) ? "9:16" : request.AspectRatio!,
            ["duration"] = duration,
            ["watermark"] = false,
            ["generate_audio"] = request.GenerateAudio ?? false
        };

        _logger.LogInformation("Jimeng 图生视频创建任务 {Endpoint} model={Model}", createUrl, model);

        var client = _httpClientFactory.CreateClient(nameof(JimengDramaProvider));
        using (var createReq = new HttpRequestMessage(HttpMethod.Post, createUrl))
        {
            createReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            if (!string.IsNullOrWhiteSpace(request.ApiSecret))
            {
                createReq.Headers.TryAddWithoutValidation("X-Api-Secret", request.ApiSecret);
            }

            createReq.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            using var createResp = await client.SendAsync(createReq, ct);
            var createRaw = await createResp.Content.ReadAsStringAsync(ct);
            if (!createResp.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Jimeng 视频任务创建失败 {(int)createResp.StatusCode}: {Truncate(createRaw, 400)}");
            }

            using var createDoc = JsonDocument.Parse(createRaw);
            var taskId = createDoc.RootElement.TryGetProperty("id", out var idEl)
                ? idEl.GetString()
                : null;
            if (string.IsNullOrWhiteSpace(taskId))
            {
                throw new InvalidOperationException("Jimeng 视频任务未返回 id。");
            }

            var deadline = DateTime.UtcNow.AddSeconds(Math.Max(120, _options.ProviderTimeoutSeconds));
            string? videoUrl = null;
            while (DateTime.UtcNow < deadline)
            {
                ct.ThrowIfCancellationRequested();
                await Task.Delay(TimeSpan.FromSeconds(Math.Max(5, _options.PollIntervalSeconds)), ct);

                var (done, failed, err, url) = await PollVideoTaskAsync(
                    client, apiKey, request.ApiBaseUrl, taskId, ct);
                if (failed)
                {
                    throw new InvalidOperationException(err ?? "Jimeng 视频生成失败。");
                }

                if (done)
                {
                    videoUrl = url;
                    break;
                }
            }

            if (string.IsNullOrWhiteSpace(videoUrl))
            {
                throw new InvalidOperationException("Jimeng 视频生成超时或未返回 video_url。");
            }

            using var download = await client.GetAsync(videoUrl, ct);
            download.EnsureSuccessStatusCode();
            var fileBytes = await download.Content.ReadAsByteArrayAsync(ct);
            var outPath = Path.Combine(Path.GetTempPath(), $"drama-jimeng-{Guid.NewGuid():N}.mp4");
            await File.WriteAllBytesAsync(outPath, fileBytes, ct);
            return outPath;
        }
    }

    private async Task<(bool Done, bool Failed, string? Error, string? VideoUrl)> PollVideoTaskAsync(
        HttpClient client,
        string apiKey,
        string? apiBaseUrl,
        string taskId,
        CancellationToken ct)
    {
        var statusUrl = ResolveVideoTaskUrl(apiBaseUrl, taskId);
        using var req = new HttpRequestMessage(HttpMethod.Get, statusUrl);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        using var response = await client.SendAsync(req, ct);
        var raw = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            return (false, true, Truncate(raw, 200), null);
        }

        using var doc = JsonDocument.Parse(raw);
        var status = doc.RootElement.TryGetProperty("status", out var st) ? st.GetString() : null;
        var done = string.Equals(status, "succeeded", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(status, "success", StringComparison.OrdinalIgnoreCase);
        var failed = string.Equals(status, "failed", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(status, "cancelled", StringComparison.OrdinalIgnoreCase);
        var url = TryReadVideoUrl(doc.RootElement);
        return (done, failed, failed ? Truncate(raw, 200) : null, url);
    }

    internal static string ResolveVideoTasksUrl(string? configured)
    {
        var raw = (configured ?? "https://ark.cn-beijing.volces.com").Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(raw))
        {
            raw = "https://ark.cn-beijing.volces.com";
        }

        if (raw.EndsWith("/api/v3/contents/generations/tasks", StringComparison.OrdinalIgnoreCase))
        {
            return raw;
        }

        if (raw.Contains("/api/v3/", StringComparison.OrdinalIgnoreCase))
        {
            var uri = new Uri(raw.Contains("://", StringComparison.Ordinal) ? raw : $"https://{raw}");
            return $"{uri.Scheme}://{uri.Authority}/api/v3/contents/generations/tasks";
        }

        return $"{raw}/api/v3/contents/generations/tasks";
    }

    internal static string ResolveVideoTaskUrl(string? configured, string taskId) =>
        $"{ResolveVideoTasksUrl(configured).TrimEnd('/')}/{taskId}";

    private static string? TryReadVideoUrl(JsonElement root)
    {
        if (root.TryGetProperty("content", out var content))
        {
            if (content.ValueKind == JsonValueKind.Object
                && content.TryGetProperty("video_url", out var vu)
                && vu.ValueKind == JsonValueKind.String)
            {
                return vu.GetString();
            }

            if (content.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in content.EnumerateArray())
                {
                    if (item.TryGetProperty("video_url", out var v2) && v2.ValueKind == JsonValueKind.String)
                    {
                        return v2.GetString();
                    }

                    if (item.TryGetProperty("url", out var u2) && u2.ValueKind == JsonValueKind.String)
                    {
                        var s = u2.GetString();
                        if (s is not null && (s.Contains(".mp4", StringComparison.OrdinalIgnoreCase) || s.StartsWith("http", StringComparison.OrdinalIgnoreCase)))
                        {
                            return s;
                        }
                    }
                }
            }
        }

        if (root.TryGetProperty("video_url", out var top) && top.ValueKind == JsonValueKind.String)
        {
            return top.GetString();
        }

        return null;
    }

    private static bool LooksLikeNonVideoModel(string model)
    {
        // doubao-seed-2-1-pro / turbo = 文本生产力模型；视频应为 seedance*
        if (model.Contains("seedance", StringComparison.OrdinalIgnoreCase)) return false;
        if (model.Contains("seedream", StringComparison.OrdinalIgnoreCase)) return true;
        if (System.Text.RegularExpressions.Regex.IsMatch(
                model, @"doubao-seed-\d", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            return true;
        }

        return false;
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max] + "…";
}
