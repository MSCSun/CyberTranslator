using System.Text.RegularExpressions;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services.Music;

namespace CyberTranslator.Api.Services;

public static class MusicSkillDefaults
{
    public const string DefaultName = "默认流行创作";

    public const string DefaultContent = """
        # 流行歌曲创作 SKILL

        ## 创作定位
        中文流行歌曲，旋律上口、结构清晰，主歌叙事、副歌记忆点强。

        ## 歌词风格
        - 使用 [Verse]、[Chorus]、[Bridge] 段落标记
        - 按目标歌曲时长写够篇幅：短歌约 90 秒、标准歌 2–3 分钟、长歌 4–5 分钟需更多主歌/副歌重复
        - 意象具体，避免空泛堆砌
        - 副歌重复核心情绪词
        - 歌词须 100% 原创，勿引用已有歌曲；歌手/风格名只写在 Style Tags，勿写进歌词示例

        ## 英文 Style Tags
        Mandopop, melodic, warm vocal, acoustic guitar, emotional

        ## Negative Tags
        noise, low quality, harsh distortion, off-key, muddy mix

        ## 人声与编曲
        - 温暖男声或清澈女声
        - 主歌偏简，副歌加入鼓组与和声
        - 情绪递进，结尾可收束或升华

        ## Suno 默认参数
        - model: suno-v5-5
        - instrumental: false
        """;

    public static string EnsureConstraints(string content)
    {
        var trimmed = content.Trim();
        if (trimmed.Contains("Style Tags", StringComparison.OrdinalIgnoreCase)) return trimmed;
        return trimmed + "\n\n## 英文 Style Tags\nMandopop, melodic, emotional\n\n## Negative Tags\nnoise, low quality";
    }

    public static MusicSkillSunoHints ExtractSunoHints(string skillContent)
    {
        var styleTags = ExtractLineValue(skillContent, "style_tags", "Style Tags", "英文 Style Tags");
        var negativeTags = ExtractLineValue(skillContent, "negative_tags", "Negative Tags");
        var model = MusicSunoCompliance.NormalizeModel(
            ExtractLineValue(skillContent, "model", "Suno 默认参数") ?? "suno-v5-5");
        var instrumentalRaw = ExtractLineValue(skillContent, "instrumental");
        bool? instrumental = instrumentalRaw switch
        {
            null => null,
            _ when bool.TryParse(instrumentalRaw, out var b) => b,
            _ => null
        };

        return new MusicSkillSunoHints(styleTags, negativeTags, model, instrumental);
    }

    private static string? ExtractLineValue(string content, params string[] keys)
    {
        foreach (var key in keys)
        {
            var pattern = $@"{Regex.Escape(key)}\s*[:：]\s*(.+)$";
            var match = Regex.Match(content, pattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);
            if (match.Success)
            {
                var value = match.Groups[1].Value.Trim();
                if (!string.IsNullOrWhiteSpace(value)) return value.TrimEnd('-', ' ');
            }

            var sectionPattern = $@"##\s*{Regex.Escape(key)}\s*\r?\n([^\n#]+)";
            var sectionMatch = Regex.Match(content, sectionPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (sectionMatch.Success)
            {
                var value = sectionMatch.Groups[1].Value.Trim();
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
        }

        return null;
    }
}
