using CyberTranslator.Core.Llm;
using System.Text.Json;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services;

public interface IMusicSkillService
{
    Task EnsureDefaultSkillAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<MusicSkillItem>> ListAsync(Guid userId, string? tagFilter = null, CancellationToken ct = default);
    Task<MusicSkillItem?> GetAsync(Guid userId, Guid id, CancellationToken ct = default);
    Task<MusicSkillItem> CreateAsync(Guid userId, CreateMusicSkillRequest request, CancellationToken ct = default);
    Task<MusicSkillItem?> UpdateAsync(Guid userId, Guid id, UpdateMusicSkillRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct = default);
    Task<GeneratedMusicSkillDraft> GenerateFromHintAsync(Guid userId, string hint, CancellationToken ct = default);
    Task<Guid> ResolveProjectSkillIdAsync(Guid userId, Guid? requestedSkillId, CancellationToken ct = default);
    Task<string> ResolveSkillContentAsync(Guid userId, Guid? skillId, CancellationToken ct = default);
    Task<MusicSkillSunoHints> ResolveSunoHintsAsync(Guid userId, Guid? skillId, CancellationToken ct = default);
}

public sealed class MusicSkillService : IMusicSkillService
{
    private readonly IMusicSkillStore _store;
    private readonly ModelRouter _router;

    public MusicSkillService(IMusicSkillStore store, ModelRouter router)
    {
        _store = store;
        _router = router;
    }

    public async Task EnsureDefaultSkillAsync(Guid userId, CancellationToken ct = default)
    {
        if (await _store.AnyForUserAsync(userId)) return;
        var now = DateTime.UtcNow;
        await _store.CreateAsync(new MusicSkillEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = MusicSkillDefaults.DefaultName,
            Content = MusicSkillDefaults.DefaultContent,
            Tags = "系统,默认",
            IsSystemDefault = true,
            CreatedAt = now,
            UpdatedAt = now
        });
    }

    public async Task<IReadOnlyList<MusicSkillItem>> ListAsync(Guid userId, string? tagFilter = null, CancellationToken ct = default)
    {
        await EnsureDefaultSkillAsync(userId, ct);
        var items = await _store.ListAsync(userId, tagFilter);
        return items.Select(ToItem).ToList();
    }

    public async Task<MusicSkillItem?> GetAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        var entity = await _store.FindByIdAsync(userId, id);
        return entity is null ? null : ToItem(entity);
    }

    public async Task<MusicSkillItem> CreateAsync(Guid userId, CreateMusicSkillRequest request, CancellationToken ct = default)
    {
        ValidateRequest(request.Name, request.Content);
        var now = DateTime.UtcNow;
        var entity = new MusicSkillEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = request.Name.Trim(),
            Content = MusicSkillDefaults.EnsureConstraints(request.Content.Trim()),
            Tags = request.Tags?.Trim(),
            IsSystemDefault = false,
            CreatedAt = now,
            UpdatedAt = now
        };
        await _store.CreateAsync(entity);
        return ToItem(entity);
    }

    public async Task<MusicSkillItem?> UpdateAsync(Guid userId, Guid id, UpdateMusicSkillRequest request, CancellationToken ct = default)
    {
        var entity = await _store.FindByIdAsync(userId, id);
        if (entity is null) return null;
        ValidateRequest(request.Name, request.Content);
        entity.Name = request.Name.Trim();
        entity.Content = MusicSkillDefaults.EnsureConstraints(request.Content.Trim());
        entity.Tags = request.Tags?.Trim();
        entity.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(entity);
        return ToItem(entity);
    }

    public Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct = default) =>
        _store.DeleteAsync(userId, id);

    public async Task<GeneratedMusicSkillDraft> GenerateFromHintAsync(Guid userId, string hint, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(hint))
        {
            throw new InvalidOperationException("请描述要解析的音乐风格或创作方向。");
        }

        const string jsonExample =
            "{\"name\":\"技能名称\",\"tags\":\"流行,华语\",\"content\":\"# 标题\\n\\n## 创作定位\\n...\\n\\n## 英文 Style Tags\\nMandopop, ...\\n\\n## Negative Tags\\nnoise, ...\\n\\n## Suno 默认参数\\n- model: suno-v5-5\\n- instrumental: false\"}";
        var prompt = $"""
            你是专业音乐制作人与 Suno AI 音乐模型提示词专家。
            用户希望创建一个可复用的「音乐创作 SKILL」，描述如下：
            {hint.Trim()}

            请生成 Markdown SKILL，必须包含以下章节：
            1. # 创作定位
            2. ## 歌词风格（强调 Suno 合规：原创歌词，歌手名仅出现在 Style Tags）
            3. ## 英文 Style Tags（一行，逗号分隔，供 Suno style_tags）
            4. ## Negative Tags（一行，逗号分隔，供 Suno negative_tags）
            5. ## 人声与编曲
            6. ## Suno 默认参数（含 model 与 instrumental）

            同时给出简短的 skill 名称（4-16字）和 tags（逗号分隔）。

            严格输出 JSON，不要 markdown 代码块：
            {jsonExample}
            """;

        var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.Music, ct);
        var raw = await resolved.Client.SendAsync(prompt, true, ct, resolved.ModelName);
        return ParseGeneratedSkill(raw);
    }

    public async Task<Guid> ResolveProjectSkillIdAsync(Guid userId, Guid? requestedSkillId, CancellationToken ct = default)
    {
        await EnsureDefaultSkillAsync(userId, ct);
        if (requestedSkillId.HasValue)
        {
            var skill = await _store.FindByIdAsync(userId, requestedSkillId.Value)
                ?? throw new InvalidOperationException("所选音乐 SKILL 不存在。");
            return skill.Id;
        }

        var first = await _store.FindFirstAsync(userId)
            ?? throw new InvalidOperationException("未找到可用的音乐 SKILL。");
        return first.Id;
    }

    public async Task<string> ResolveSkillContentAsync(Guid userId, Guid? skillId, CancellationToken ct = default)
    {
        await EnsureDefaultSkillAsync(userId, ct);
        MusicSkillEntity? entity;
        if (skillId.HasValue)
        {
            entity = await _store.FindByIdAsync(userId, skillId.Value);
        }
        else
        {
            entity = await _store.FindFirstAsync(userId);
        }

        return MusicSkillDefaults.EnsureConstraints(entity?.Content ?? MusicSkillDefaults.DefaultContent);
    }

    public async Task<MusicSkillSunoHints> ResolveSunoHintsAsync(Guid userId, Guid? skillId, CancellationToken ct = default)
    {
        var content = await ResolveSkillContentAsync(userId, skillId, ct);
        return MusicSkillDefaults.ExtractSunoHints(content);
    }

    private static GeneratedMusicSkillDraft ParseGeneratedSkill(string raw)
    {
        var json = ExtractJson(raw) ?? raw.Trim();
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var name = root.GetProperty("name").GetString()?.Trim();
            var content = root.GetProperty("content").GetString()?.Trim();
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(content))
            {
                throw new InvalidOperationException("AI 未返回有效的 SKILL 内容。");
            }

            var tags = root.TryGetProperty("tags", out var tagsEl) ? tagsEl.GetString()?.Trim() : null;
            return new GeneratedMusicSkillDraft(name, MusicSkillDefaults.EnsureConstraints(content), tags);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"AI 返回格式无效：{ex.Message}");
        }
    }

    private static string? ExtractJson(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        return text[start..(end + 1)];
    }

    private static void ValidateRequest(string name, string content)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("SKILL 名称不能为空。");
        if (string.IsNullOrWhiteSpace(content)) throw new InvalidOperationException("SKILL 内容不能为空。");
    }

    private static MusicSkillItem ToItem(MusicSkillEntity entity) => new(
        entity.Id,
        entity.Name,
        entity.Content,
        entity.Tags,
        entity.IsSystemDefault,
        entity.CreatedAt,
        entity.UpdatedAt);
}
