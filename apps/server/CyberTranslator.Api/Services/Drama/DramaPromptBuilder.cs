using System.Text;
using System.Text.RegularExpressions;
using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services.Drama;

/// <summary>统一风格前缀与人物锁定描述，保证情绪版与分镜提示词一致。</summary>
public static class DramaPromptBuilder
{
    public const string VerticalConstraint = "竖屏构图，画幅9:16";

    /// <summary>禁止画面出现字幕/水印/UI 等无关文字（出图与动态共用）。</summary>
    public const string NoTextConstraint =
        "画面无任何文字、无汉字、无字母、无字幕、无标题、无水印、无Logo、无UI、无招牌字、无可读符号";

    /// <summary>去 AI 味与人物一致性的硬约束（追加在提示词末尾）。</summary>
    public const string CinematicConstraint =
        "电影级实拍光感，自然皮肤质感，避免塑料脸与过度磨皮，构图略有景深与空气透视，色调统一，人物五官与服装跨镜头严格一致";

    public static readonly string[] EmotionKeys = ["neutral", "happy", "sad", "angry", "surprised"];

    public static string BuildStylePrefix(string? skillStylePrefix) =>
        string.IsNullOrWhiteSpace(skillStylePrefix)
            ? "国风动漫电影感，电影布光，竖屏9:16"
            : skillStylePrefix.Trim();

    public static string BuildCharacterLock(DramaScriptCharacter character)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(character.ImagePrompt))
        {
            parts.Add(character.ImagePrompt.Trim());
        }
        else
        {
            parts.Add($"角色{character.Name}");
            var appearance = DramaScriptJson.ResolveAppearance(character);
            if (!string.IsNullOrWhiteSpace(appearance) && appearance != "未设定")
            {
                parts.Add(appearance);
            }

            if (!string.IsNullOrWhiteSpace(character.Clothing)) parts.Add(character.Clothing.Trim());
            if (!string.IsNullOrWhiteSpace(character.Features)) parts.Add(character.Features.Trim());
        }

        if (parts.Count == 0)
        {
            parts.Add($"角色{character.Name}");
        }

        return string.Join("，", parts);
    }

    public static string BuildEmotionPrompt(
        string stylePrefix,
        DramaScriptCharacter character,
        string emotionKey)
    {
        var lockText = BuildCharacterLock(character);
        var emotion = ResolveEmotionText(character, emotionKey);
        return JoinParts(
            stylePrefix,
            lockText,
            $"半身肖像，{emotion}",
            "同一人物外观完全一致",
            VerticalConstraint,
            CinematicConstraint,
            NoTextConstraint);
    }

    public static string BuildPortraitPrompt(string stylePrefix, DramaScriptCharacter character) =>
        JoinParts(
            stylePrefix,
            BuildCharacterLock(character),
            "全身角色设定图，面部清晰，站姿，中性表情，白底或简洁背景",
            "同一人物外观完全一致",
            VerticalConstraint,
            CinematicConstraint,
            NoTextConstraint);

    public static string BuildShotPrompt(
        string stylePrefix,
        DramaScriptDocument script,
        DramaScriptShot shot)
    {
        var locks = new StringBuilder();
        var names = shot.CharacterNames ?? Array.Empty<string>();
        foreach (var name in names)
        {
            var character = script.Characters.FirstOrDefault(c =>
                c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (character is null) continue;
            locks.Append(BuildCharacterLock(character));
            locks.Append("，");
        }

        var shotSize = shot.ShotSize ?? shot.Camera;
        var cleanedVisual = SanitizeVisualPrompt(shot.VisualPrompt);
        var lockText = locks.ToString().Trim('，', ' ', ',');
        return JoinParts(
            stylePrefix,
            string.IsNullOrWhiteSpace(lockText) ? null : $"人物锁定：{lockText}",
            cleanedVisual,
            shotSize,
            shot.CameraMove,
            "人物与人物库设定完全一致，禁止换脸换装",
            VerticalConstraint,
            CinematicConstraint,
            NoTextConstraint);
    }

    /// <summary>去掉 visualPrompt 里容易导致模型「把字画进画面」的指令残留。</summary>
    public static string? SanitizeVisualPrompt(string? visualPrompt)
    {
        if (string.IsNullOrWhiteSpace(visualPrompt)) return visualPrompt;
        var t = visualPrompt.Trim();
        // 常见污染：把旁白/标题写进画面描述
        t = Regex.Replace(t, @"[「」『』【】]", " ");
        t = Regex.Replace(t, @"\b(title|subtitle|caption|watermark|logo text|文字|字幕|标题)\b[:：]?\s*", "", RegexOptions.IgnoreCase);
        return t.Trim();
    }

    public static string? ResolveEmotionText(DramaScriptCharacter character, string emotionKey)
    {
        var emo = character.EmotionPrompts;
        var fromSheet = emotionKey.ToLowerInvariant() switch
        {
            "neutral" => emo?.Neutral,
            "happy" => emo?.Happy,
            "sad" => emo?.Sad,
            "angry" => emo?.Angry,
            "surprised" => emo?.Surprised,
            _ => null
        };

        if (!string.IsNullOrWhiteSpace(fromSheet)) return fromSheet.Trim();

        return emotionKey.ToLowerInvariant() switch
        {
            "neutral" => "表情平静自然",
            "happy" => "微笑愉悦",
            "sad" => "悲伤含泪",
            "angry" => "愤怒凌厉",
            "surprised" => "惊讶睁眼",
            _ => $"{emotionKey}表情"
        };
    }

    public static string SafeCharacterFolderName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? "character" : cleaned;
    }

    private static string JoinParts(params string?[] parts)
    {
        var filtered = parts
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p!.Trim().Trim(',', '，'))
            .Where(p => p.Length > 0);
        return string.Join("，", filtered);
    }
}
