namespace CyberTranslator.Api.Options;

public sealed class MusicOptions
{
    public const string SectionName = "Music";

    public string StorageRoot { get; set; } = "storage/music";

    /// <summary>默认音频 Provider：Suno / Replicate / MusicGenSidecar / Demo</summary>
    public string DefaultProvider { get; set; } = "Suno";

    public string SunoApiBaseUrl { get; set; } = "https://www.suno-api.io";

    public string? SunoApiKey { get; set; }

    public string SunoModel { get; set; } = "suno-v5-5";

    public string ReplicateModel { get; set; } = "meta/musicgen:671ac645ce5e552cc63a54a2bbff63fcf798043055d2dac5fc9eef882244a2f2";

    public string? ReplicateApiKey { get; set; }

    public string MusicGenSidecarUrl { get; set; } = "http://localhost:8090";

    public int MaxDurationSeconds { get; set; } = 240;

    public int PollIntervalSeconds { get; set; } = 5;

    public int MaxPollAttempts { get; set; } = 120;

    /// <summary>Suno 提交/查询 HTTP 超时（秒）。代理偶发较慢，默认 10 分钟。</summary>
    public int SunoSubmitTimeoutSeconds { get; set; } = 600;

    /// <summary>Suno 音频下载 HTTP 超时（秒）。</summary>
    public int SunoDownloadTimeoutSeconds { get; set; } = 900;

    /// <summary>无 API Key 时生成演示 WAV（仅开发环境建议启用）</summary>
    public bool EnableDemoProvider { get; set; }

    /// <summary>OpenAI 兼容 Whisper API 根地址，如 https://api.openai.com</summary>
    public string? WhisperApiBaseUrl { get; set; }

    public string? WhisperApiKey { get; set; }

    public string WhisperModel { get; set; } = "whisper-1";

    public int WhisperTimeoutSeconds { get; set; } = 300;
}
