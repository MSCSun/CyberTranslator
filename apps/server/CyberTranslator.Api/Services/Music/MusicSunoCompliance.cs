using System.Text.RegularExpressions;

namespace CyberTranslator.Api.Services.Music;

/// <summary>Suno 歌词合规：降低版权检测误拒概率，并翻译常见错误。</summary>
public static class MusicSunoCompliance
{
    public const string LyricsPromptRules = """
        - 必须 100% 原创，不得引用、改写或模仿任何已有歌曲、歌词名句、影视台词
        - 歌词正文中不得出现真实歌手、乐队、歌曲、专辑、电影名称
        - 可借鉴情绪与风格，但用词与句式必须全新
        - Suno 会拒绝疑似版权内容，务必避免与热门歌曲相似的固定搭配或副歌句
        """;

    public static bool IsCopyrightRejection(string? message) =>
        !string.IsNullOrWhiteSpace(message) &&
        (message.Contains("copyright", StringComparison.OrdinalIgnoreCase)
         || message.Contains("copyrighted material", StringComparison.OrdinalIgnoreCase)
         || message.Contains("版权", StringComparison.OrdinalIgnoreCase));

    public static string TranslateError(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return "Suno 生成失败。";
        }

        if (IsCopyrightRejection(message))
        {
            return "歌词被 Suno 判定可能涉及版权内容。请使用完全原创歌词（勿粘贴已有歌曲），或重新 AI 生成歌词后再试。";
        }

        if (message.Contains("model_not_found", StringComparison.OrdinalIgnoreCase)
            || message.Contains("No available channel for model", StringComparison.OrdinalIgnoreCase))
        {
            return "Suno 模型不可用（当前渠道不支持该版本）。请在生成对话框或「音乐 Provider」中将模型改为 suno-v5-5 后重试。";
        }

        return message.Trim();
    }

    /// <summary>
    /// 将 Suno / chirp 内部模型名规范为当前渠道支持的 suno-v* 名称。
    /// 旧版 v3 在多数 distributor 已下线，统一回退到 suno-v5-5。
    /// </summary>
    public static string NormalizeModel(string? modelName, string fallback = "suno-v5-5")
    {
        var raw = modelName?.Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        var key = raw.ToLowerInvariant();
        return key switch
        {
            "suno-v5-5" or "suno-v5" or "suno-v4-5" or "suno-v4-5-all" or "suno-v4-5-plus" or "suno-v4" => raw,
            "chirp-fenix" or "chirp-v5" => "suno-v5-5",
            "chirp-v3-5" or "suno-v3-5" or "chirp-v3" or "suno-v3" or "suno-v2" or "chirp-v2" => fallback,
            _ when key.StartsWith("chirp-", StringComparison.Ordinal) => fallback,
            _ when key.StartsWith("suno-v3", StringComparison.Ordinal) => fallback,
            _ when key.StartsWith("suno-v2", StringComparison.Ordinal) => fallback,
            _ => raw
        };
    }

    public static string PrepareLyrics(string lyrics)
    {
        var text = lyrics.Trim();
        text = text.Replace('\u201c', '"').Replace('\u201d', '"');
        text = text.Replace('\u2018', '\'').Replace('\u2019', '\'');
        text = Regex.Replace(text, @"\r\n?", "\n");
        return text.Trim();
    }
}
