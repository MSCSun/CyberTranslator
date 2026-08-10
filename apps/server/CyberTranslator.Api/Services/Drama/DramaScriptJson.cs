using System.Text.Json;
using System.Text.Json.Serialization;
using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services.Drama;

public static class DramaScriptJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true
    };

    public static string Serialize(DramaScriptDocument doc) => JsonSerializer.Serialize(doc, Options);

    public static DramaScriptDocument? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var raw = JsonSerializer.Deserialize<DramaScriptDocument>(json, Options);
            return raw is null ? null : NormalizeDocument(raw);
        }
        catch
        {
            return null;
        }
    }

    public static DramaScriptDocument ParseFromLlm(string raw, int maxShots)
    {
        var json = ExtractJson(raw) ?? raw.Trim();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var synopsis = ReadString(root, "synopsis") ?? "本集漫剧";
        var characters = ParseCharacters(root);
        var shots = ParseShots(root, maxShots);

        if (shots.Count == 0)
        {
            throw new InvalidOperationException("AI 未返回有效分镜列表。");
        }

        return new DramaScriptDocument(synopsis, characters, shots);
    }

    public static DramaScriptDocument MergeCharacters(
        DramaScriptDocument existing,
        IReadOnlyList<DramaScriptCharacter> characters) =>
        new(existing.Synopsis, characters, existing.Shots);

    public static DramaScriptDocument WithUpdatedCharacter(
        DramaScriptDocument existing,
        DramaScriptCharacter character)
    {
        var list = existing.Characters.ToList();
        var idx = list.FindIndex(c => c.Name.Equals(character.Name, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0) list[idx] = character;
        else list.Add(character);
        return new DramaScriptDocument(existing.Synopsis, list, existing.Shots);
    }

    public static DramaScriptDocument WithShotKeyframe(
        DramaScriptDocument existing,
        int shotIndex,
        string? keyframePath)
    {
        var shots = existing.Shots.Select(s =>
        {
            if (s.Index != shotIndex) return s;
            return s with { KeyframePath = keyframePath, ClipPath = keyframePath is null ? null : s.ClipPath };
        }).ToList();
        return new DramaScriptDocument(existing.Synopsis, existing.Characters, shots);
    }

    public static DramaScriptDocument WithShotClip(
        DramaScriptDocument existing,
        int shotIndex,
        string? clipPath)
    {
        var shots = existing.Shots.Select(s =>
        {
            if (s.Index != shotIndex) return s;
            return s with { ClipPath = clipPath };
        }).ToList();
        return new DramaScriptDocument(existing.Synopsis, existing.Characters, shots);
    }

    public static string ToMarkdown(DramaScriptDocument doc)
    {
        var lines = new List<string> { $"# {doc.Synopsis}", "" };
        if (doc.Characters.Count > 0)
        {
            lines.Add("## 人物表");
            foreach (var c in doc.Characters)
            {
                lines.Add($"- **{c.Name}**（{c.Role ?? "角色"}）：{ResolveAppearance(c)}");
            }

            lines.Add("");
        }

        foreach (var shot in doc.Shots)
        {
            lines.Add($"## 镜头 {shot.Index} ({shot.DurationSec}s)");
            var size = shot.ShotSize ?? shot.Camera;
            if (!string.IsNullOrWhiteSpace(size) || !string.IsNullOrWhiteSpace(shot.CameraMove))
            {
                lines.Add($"**镜头语言**：{size} / {shot.CameraMove}");
            }

            if (shot.CharacterNames is { Count: > 0 })
            {
                lines.Add($"**出场**：{string.Join("、", shot.CharacterNames)}");
            }

            if (!string.IsNullOrWhiteSpace(shot.Narration))
            {
                lines.Add($"**旁白**：{shot.Narration}");
            }

            if (shot.Dialogue is not null)
            {
                foreach (var d in shot.Dialogue)
                {
                    lines.Add($"**{d.Speaker}**：{d.Text}");
                }
            }

            if (!string.IsNullOrWhiteSpace(shot.Sfx))
            {
                lines.Add($"**音效**：{shot.Sfx}");
            }

            if (!string.IsNullOrWhiteSpace(shot.VisualPrompt))
            {
                lines.Add($"*画面*：{shot.VisualPrompt}");
            }

            lines.Add("");
        }

        return string.Join('\n', lines);
    }

    public static string ResolveAppearance(DramaScriptCharacter c) =>
        FirstNonEmpty(c.Appearance, c.AppearanceHint, c.Features, c.Clothing) ?? "未设定";

    public static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    private static DramaScriptDocument NormalizeDocument(DramaScriptDocument doc)
    {
        var characters = doc.Characters.Select(NormalizeCharacter).ToList();
        var shots = doc.Shots.Select(NormalizeShot).ToList();
        return new DramaScriptDocument(doc.Synopsis, characters, shots);
    }

    private static DramaScriptCharacter NormalizeCharacter(DramaScriptCharacter c)
    {
        var appearance = FirstNonEmpty(c.Appearance, c.AppearanceHint);
        return c with
        {
            Appearance = appearance,
            AppearanceHint = appearance,
            ReferenceImagePaths = c.ReferenceImagePaths ?? Array.Empty<string>(),
            EmotionPrompts = c.EmotionPrompts ?? new DramaEmotionPrompts(null, null, null, null, null)
        };
    }

    private static DramaScriptShot NormalizeShot(DramaScriptShot s)
    {
        var shotSize = FirstNonEmpty(s.ShotSize, s.Camera);
        return s with
        {
            ShotSize = shotSize,
            Camera = shotSize,
            CharacterNames = s.CharacterNames ?? Array.Empty<string>()
        };
    }

    private static List<DramaScriptCharacter> ParseCharacters(JsonElement root)
    {
        var characters = new List<DramaScriptCharacter>();
        if (!root.TryGetProperty("characters", out var charsEl) || charsEl.ValueKind != JsonValueKind.Array)
        {
            return characters;
        }

        foreach (var c in charsEl.EnumerateArray())
        {
            var name = ReadString(c, "name");
            if (string.IsNullOrWhiteSpace(name)) continue;

            DramaEmotionPrompts? emotions = null;
            if (c.TryGetProperty("emotionPrompts", out var emoEl) && emoEl.ValueKind == JsonValueKind.Object)
            {
                emotions = new DramaEmotionPrompts(
                    ReadString(emoEl, "neutral"),
                    ReadString(emoEl, "happy"),
                    ReadString(emoEl, "sad"),
                    ReadString(emoEl, "angry"),
                    ReadString(emoEl, "surprised"));
            }

            var refs = ReadStringArray(c, "referenceImagePaths");
            var appearance = FirstNonEmpty(ReadString(c, "appearance"), ReadString(c, "appearanceHint"));

            characters.Add(new DramaScriptCharacter(
                name,
                ReadString(c, "role"),
                appearance,
                ReadString(c, "clothing"),
                ReadString(c, "features"),
                ReadString(c, "voiceHint"),
                ReadString(c, "imagePrompt"),
                emotions,
                refs,
                appearance));
        }

        return characters;
    }

    private static List<DramaScriptShot> ParseShots(JsonElement root, int maxShots)
    {
        var shots = new List<DramaScriptShot>();
        if (!root.TryGetProperty("shots", out var shotsEl) || shotsEl.ValueKind != JsonValueKind.Array)
        {
            return shots;
        }

        var index = 1;
        foreach (var s in shotsEl.EnumerateArray())
        {
            if (index > maxShots) break;
            var dialogues = new List<DramaScriptDialogueLine>();
            if (s.TryGetProperty("dialogue", out var dlgEl) && dlgEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var d in dlgEl.EnumerateArray())
                {
                    var speaker = ReadString(d, "speaker") ?? "角色";
                    var text = ReadString(d, "text");
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        dialogues.Add(new DramaScriptDialogueLine(speaker, text));
                    }
                }
            }

            var duration = s.TryGetProperty("durationSec", out var durEl) && durEl.TryGetDouble(out var dVal)
                ? dVal
                : 8.0;

            var cameraLegacy = ReadString(s, "camera");
            var shotSize = FirstNonEmpty(ReadString(s, "shotSize"), cameraLegacy);
            var cameraMove = ReadString(s, "cameraMove");
            var characterNames = ReadStringArray(s, "characterNames");

            shots.Add(new DramaScriptShot(
                s.TryGetProperty("index", out var idxEl) && idxEl.TryGetInt32(out var idx) ? idx : index,
                Math.Clamp(duration, 5, 12),
                ReadString(s, "narration"),
                dialogues.Count > 0 ? dialogues : null,
                ReadString(s, "visualPrompt"),
                shotSize,
                cameraMove,
                ReadString(s, "sfx"),
                characterNames,
                ReadString(s, "keyframePath"),
                shotSize));
            index++;
        }

        return shots;
    }

    private static IReadOnlyList<string> ReadStringArray(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<string>();
        }

        return arr.EnumerateArray()
            .Select(x => x.ValueKind == JsonValueKind.String ? x.GetString()?.Trim() : x.ToString())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Cast<string>()
            .ToList();
    }

    private static string? ReadString(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var value)) return null;
        return value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : value.ToString().Trim();
    }

    private static string? ExtractJson(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        return text[start..(end + 1)];
    }
}
