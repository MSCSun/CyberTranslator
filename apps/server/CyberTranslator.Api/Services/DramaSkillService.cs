using CyberTranslator.Core.Llm;
using System.Text.Json;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services;

public interface IDramaSkillService
{
    Task EnsureDefaultSkillAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<DramaSkillItem>> ListAsync(Guid userId, string? tagFilter = null, CancellationToken ct = default);
    Task<DramaSkillItem?> GetAsync(Guid userId, Guid id, CancellationToken ct = default);
    Task<DramaSkillItem> CreateAsync(Guid userId, CreateDramaSkillRequest request, CancellationToken ct = default);
    Task<DramaSkillItem?> UpdateAsync(Guid userId, Guid id, UpdateDramaSkillRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct = default);
    Task<GeneratedDramaSkillDraft> GenerateFromHintAsync(Guid userId, string hint, CancellationToken ct = default);
    Task<Guid> ResolveProjectSkillIdAsync(Guid userId, Guid? requestedSkillId, CancellationToken ct = default);
    Task<string> ResolveSkillContentAsync(Guid userId, Guid? skillId, CancellationToken ct = default);
    Task<DramaSkillVisualHints> ResolveVisualHintsAsync(Guid userId, Guid? skillId, CancellationToken ct = default);
}

public sealed class DramaSkillService : IDramaSkillService
{
    private readonly IDramaSkillStore _store;
    private readonly ModelRouter _router;

    public DramaSkillService(IDramaSkillStore store, ModelRouter router)
    {
        _store = store;
        _router = router;
    }

    public async Task EnsureDefaultSkillAsync(Guid userId, CancellationToken ct = default)
    {
        if (await _store.AnyForUserAsync(userId)) return;
        var now = DateTime.UtcNow;
        await _store.CreateAsync(new DramaSkillEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = DramaSkillDefaults.DefaultName,
            Content = DramaSkillDefaults.DefaultContent,
            Tags = "系统,默认",
            IsSystemDefault = true,
            CreatedAt = now,
            UpdatedAt = now
        });
    }

    public async Task<IReadOnlyList<DramaSkillItem>> ListAsync(Guid userId, string? tagFilter = null, CancellationToken ct = default)
    {
        await EnsureDefaultSkillAsync(userId, ct);
        return (await _store.ListAsync(userId, tagFilter)).Select(ToItem).ToList();
    }

    public async Task<DramaSkillItem?> GetAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        var entity = await _store.FindByIdAsync(userId, id);
        return entity is null ? null : ToItem(entity);
    }

    public async Task<DramaSkillItem> CreateAsync(Guid userId, CreateDramaSkillRequest request, CancellationToken ct = default)
    {
        ValidateRequest(request.Name, request.Content);
        var now = DateTime.UtcNow;
        var entity = new DramaSkillEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = request.Name.Trim(),
            Content = DramaSkillDefaults.EnsureConstraints(request.Content.Trim()),
            Tags = request.Tags?.Trim(),
            IsSystemDefault = false,
            CreatedAt = now,
            UpdatedAt = now
        };
        await _store.CreateAsync(entity);
        return ToItem(entity);
    }

    public async Task<DramaSkillItem?> UpdateAsync(Guid userId, Guid id, UpdateDramaSkillRequest request, CancellationToken ct = default)
    {
        var entity = await _store.FindByIdAsync(userId, id);
        if (entity is null) return null;
        ValidateRequest(request.Name, request.Content);
        entity.Name = request.Name.Trim();
        entity.Content = DramaSkillDefaults.EnsureConstraints(request.Content.Trim());
        entity.Tags = request.Tags?.Trim();
        entity.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(entity);
        return ToItem(entity);
    }

    public Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct = default) =>
        _store.DeleteAsync(userId, id);

    public async Task<GeneratedDramaSkillDraft> GenerateFromHintAsync(Guid userId, string hint, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(hint))
        {
            throw new InvalidOperationException("请描述漫剧风格或创作方向。");
        }

        const string jsonExample =
            "{\"name\":\"技能名称\",\"tags\":\"竖屏,悬疑\",\"content\":\"# 创作定位\\n...\\n\\n## 视觉风格前缀\\nanime style, ...\\n\\n## 节奏\\nfast-paced\\n\\n## 画幅\\naspect_ratio: 9:16\"}";
        var prompt = $"""
            你是专业短视频漫剧策划与分镜导演。
            用户希望创建一个可复用的「漫剧创作 SKILL」，描述如下：
            {hint.Trim()}

            请生成 Markdown SKILL，必须包含：
            1. # 创作定位
            2. ## 剧本风格
            3. ## 视觉风格前缀（一行英文，供 AI 绘图/视频）
            4. ## 镜头语言
            5. ## 节奏
            6. ## 画幅（aspect_ratio: 9:16）

            同时给出 skill 名称（4-16字）和 tags（逗号分隔）。
            严格输出 JSON，不要 markdown 代码块：
            {jsonExample}
            """;

        var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.Drama, ct);
        var raw = await resolved.Client.SendAsync(prompt, true, ct, resolved.ModelName);
        return ParseGeneratedSkill(raw);
    }

    public async Task<Guid> ResolveProjectSkillIdAsync(Guid userId, Guid? requestedSkillId, CancellationToken ct = default)
    {
        await EnsureDefaultSkillAsync(userId, ct);
        if (requestedSkillId.HasValue)
        {
            var skill = await _store.FindByIdAsync(userId, requestedSkillId.Value)
                ?? throw new InvalidOperationException("所选漫剧 SKILL 不存在。");
            return skill.Id;
        }

        var first = await _store.FindFirstAsync(userId)
            ?? throw new InvalidOperationException("未找到可用的漫剧 SKILL。");
        return first.Id;
    }

    public async Task<string> ResolveSkillContentAsync(Guid userId, Guid? skillId, CancellationToken ct = default)
    {
        await EnsureDefaultSkillAsync(userId, ct);
        DramaSkillEntity? entity = skillId.HasValue
            ? await _store.FindByIdAsync(userId, skillId.Value)
            : await _store.FindFirstAsync(userId);
        return DramaSkillDefaults.EnsureConstraints(entity?.Content ?? DramaSkillDefaults.DefaultContent);
    }

    public async Task<DramaSkillVisualHints> ResolveVisualHintsAsync(Guid userId, Guid? skillId, CancellationToken ct = default)
    {
        var content = await ResolveSkillContentAsync(userId, skillId, ct);
        return DramaSkillDefaults.ExtractVisualHints(content);
    }

    private static GeneratedDramaSkillDraft ParseGeneratedSkill(string raw)
    {
        var json = ExtractJson(raw) ?? raw.Trim();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var name = root.GetProperty("name").GetString()?.Trim();
        var content = root.GetProperty("content").GetString()?.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException("AI 未返回有效的 SKILL 内容。");
        }

        var tags = root.TryGetProperty("tags", out var tagsEl) ? tagsEl.GetString()?.Trim() : null;
        return new GeneratedDramaSkillDraft(name, DramaSkillDefaults.EnsureConstraints(content), tags);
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

    private static DramaSkillItem ToItem(DramaSkillEntity entity) => new(
        entity.Id,
        entity.Name,
        entity.Content,
        entity.Tags,
        entity.IsSystemDefault,
        entity.CreatedAt,
        entity.UpdatedAt);
}
