namespace CyberTranslator.Api.Options;

/// <summary>远程 OpenAI 兼容 API（含 HyunAPI）限流与重试。</summary>
public sealed class RemoteApiOptions
{
    public const string SectionName = "RemoteApi";

    /// <summary>
    /// 两次 chat/completions 之间的最小间隔（秒）。
    /// HyunAPI Free 为 1 RPM，默认 62；付费档可改为 0～3。
    /// </summary>
    public int MinIntervalSeconds { get; set; } = 62;
}
