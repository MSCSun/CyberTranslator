namespace CyberTranslator.Api.Options;

public sealed class DramaOptions
{
    public const string SectionName = "Drama";

    public string StorageRoot { get; set; } = "storage/drama";

    public string DefaultProvider { get; set; } = "Demo";

    public int DefaultEpisodeDurationSeconds { get; set; } = 90;

    public int MaxShotsPerEpisode { get; set; } = 20;

    public int PollIntervalSeconds { get; set; } = 5;

    public int MaxSourceChars { get; set; } = 4000;

    public string? FfmpegPath { get; set; }

    public bool EnableDemoProvider { get; set; } = true;

    public string? ReplicateApiKey { get; set; }

    public string ReplicateImageModel { get; set; } = "black-forest-labs/flux-schnell";

    public string ReplicateVideoModel { get; set; } = "stability-ai/stable-video-diffusion";

    public string DramaSidecarUrl { get; set; } = "http://localhost:8091";

    public string JimengApiBaseUrl { get; set; } = "https://ark.cn-beijing.volces.com";

    public string JimengImageModel { get; set; } = "doubao-seedream-5-0-pro-260628";

    /// <summary>即梦 / 方舟视频模型接入点（Seedance 等）。</summary>
    public string JimengVideoModel { get; set; } = "doubao-seedance-1-0-pro-250528";

    /// <summary>汇云 API OpenAI 兼容根地址（含 /v1）。</summary>
    public string HyunApiBaseUrl { get; set; } = "https://ai.hyunapi.top/v1";

    /// <summary>HyunAPI 文生图默认模型（可按渠道可用清单调整）。</summary>
    public string HyunApiImageModel { get; set; } = "flux-schnell";

    /// <summary>HyunAPI 图生视频默认模型（优先 MiniMax Hailuo 专用口；可灵走 /kling/v1/videos/image2video）。</summary>
    public string HyunApiVideoModel { get; set; } = "MiniMax-Hailuo-2.3";

    /// <summary>图生视频创建路径（相对 /v1）；通用口为 video/generations。</summary>
    public string HyunApiVideoCreatePath { get; set; } = "video/generations";

    /// <summary>HyunAPI TTS 模型（OpenAI 兼容 /v1/audio/speech）。</summary>
    public string HyunApiTtsModel { get; set; } = "tts-1";

    /// <summary>HyunAPI TTS 默认音色。</summary>
    public string HyunApiTtsVoice { get; set; } = "alloy";

    public int ProviderTimeoutSeconds { get; set; } = 600;

    public int DownloadTimeoutSeconds { get; set; } = 900;
}
