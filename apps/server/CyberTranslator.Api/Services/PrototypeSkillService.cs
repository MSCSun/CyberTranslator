using CyberTranslator.Core.Llm;
using System.Text.Json;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services;

public interface IPrototypeSkillService
{
    Task EnsureDefaultSkillAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<PrototypeSkillItem>> ListAsync(Guid userId, string? tagFilter = null, CancellationToken ct = default);
    Task<PrototypeSkillItem?> GetAsync(Guid userId, Guid id, CancellationToken ct = default);
    Task<PrototypeSkillItem> CreateAsync(Guid userId, CreatePrototypeSkillRequest request, CancellationToken ct = default);
    Task<PrototypeSkillItem?> UpdateAsync(Guid userId, Guid id, UpdatePrototypeSkillRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct = default);
    Task<GeneratedPrototypeSkillDraft> GenerateFromHintAsync(Guid userId, string hint, CancellationToken ct = default);
    Task<Guid> ResolveSkillIdAsync(Guid userId, Guid? requestedSkillId, CancellationToken ct = default);
    Task<string> ResolveSkillContentAsync(Guid userId, Guid? skillId, CancellationToken ct = default);
}

public sealed class PrototypeSkillService : IPrototypeSkillService
{
    private readonly IPrototypeSkillStore _store;
    private readonly ModelRouter _router;

    public PrototypeSkillService(IPrototypeSkillStore store, ModelRouter router)
    {
        _store = store;
        _router = router;
    }

    public async Task EnsureDefaultSkillAsync(Guid userId, CancellationToken ct = default)
    {
        if (await _store.AnyForUserAsync(userId)) return;
        var now = DateTime.UtcNow;
        await _store.CreateAsync(new PrototypeSkillEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = PrototypeSkillDefaults.DefaultName,
            Content = PrototypeSkillDefaults.DefaultContent,
            Tags = "系统,默认,移动端",
            IsSystemDefault = true,
            CreatedAt = now,
            UpdatedAt = now
        });
    }

    public async Task<IReadOnlyList<PrototypeSkillItem>> ListAsync(Guid userId, string? tagFilter = null, CancellationToken ct = default)
    {
        await EnsureDefaultSkillAsync(userId, ct);
        return (await _store.ListAsync(userId, tagFilter)).Select(ToItem).ToList();
    }

    public async Task<PrototypeSkillItem?> GetAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        var entity = await _store.FindByIdAsync(userId, id);
        return entity is null ? null : ToItem(entity);
    }

    public async Task<PrototypeSkillItem> CreateAsync(Guid userId, CreatePrototypeSkillRequest request, CancellationToken ct = default)
    {
        ValidateRequest(request.Name, request.Content);
        var now = DateTime.UtcNow;
        var entity = new PrototypeSkillEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = request.Name.Trim(),
            Content = PrototypeSkillDefaults.EnsureConstraints(request.Content.Trim()),
            Tags = request.Tags?.Trim(),
            IsSystemDefault = false,
            CreatedAt = now,
            UpdatedAt = now
        };
        await _store.CreateAsync(entity);
        return ToItem(entity);
    }

    public async Task<PrototypeSkillItem?> UpdateAsync(Guid userId, Guid id, UpdatePrototypeSkillRequest request, CancellationToken ct = default)
    {
        var entity = await _store.FindByIdAsync(userId, id);
        if (entity is null) return null;
        ValidateRequest(request.Name, request.Content);
        entity.Name = request.Name.Trim();
        entity.Content = PrototypeSkillDefaults.EnsureConstraints(request.Content.Trim());
        entity.Tags = request.Tags?.Trim();
        entity.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(entity);
        return ToItem(entity);
    }

    public Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct = default) =>
        _store.DeleteAsync(userId, id);

    public async Task<GeneratedPrototypeSkillDraft> GenerateFromHintAsync(Guid userId, string hint, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(hint))
            throw new InvalidOperationException("请描述 UI 风格或设计方向。");

        const string jsonExample =
            "{\"name\":\"技能名称\",\"tags\":\"电商,简洁\",\"content\":\"# 设计定位\\n...\\n\\n## 视觉规范\\n...\\n\\n## HTML 输出约束\\n...\"}";
        var prompt = $"""
            你是资深移动端 UI 设计系统专家。
            用户希望创建一个可复用的「UI 原型 SKILL」，描述如下：
            {hint.Trim()}

            请生成 Markdown SKILL，必须包含：
            1. # 设计定位
            2. ## 视觉规范（色彩、字体、间距、组件气质）
            3. ## 交互与结构
            4. ## HTML 输出约束（强调 393×852、禁止 phone-frame 外框、禁止外链脚本）

            同时给出 skill 名称（4-16字）和 tags（逗号分隔）。
            严格输出 JSON，不要 markdown 代码块：
            {jsonExample}
            """;

        var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.UiPrototype, ct);
        var raw = await resolved.Client.SendAsync(prompt, true, ct, resolved.ModelName);
        return ParseGeneratedSkill(raw);
    }

    public async Task<Guid> ResolveSkillIdAsync(Guid userId, Guid? requestedSkillId, CancellationToken ct = default)
    {
        await EnsureDefaultSkillAsync(userId, ct);
        if (requestedSkillId.HasValue)
        {
            var skill = await _store.FindByIdAsync(userId, requestedSkillId.Value)
                ?? throw new InvalidOperationException("所选 UI SKILL 不存在。");
            return skill.Id;
        }

        var first = await _store.FindFirstAsync(userId)
            ?? throw new InvalidOperationException("未找到可用的 UI SKILL。");
        return first.Id;
    }

    public async Task<string> ResolveSkillContentAsync(Guid userId, Guid? skillId, CancellationToken ct = default)
    {
        await EnsureDefaultSkillAsync(userId, ct);
        PrototypeSkillEntity? entity = skillId.HasValue
            ? await _store.FindByIdAsync(userId, skillId.Value)
            : await _store.FindFirstAsync(userId);
        return PrototypeSkillDefaults.EnsureConstraints(entity?.Content ?? PrototypeSkillDefaults.DefaultContent);
    }

    private static GeneratedPrototypeSkillDraft ParseGeneratedSkill(string raw)
    {
        var json = ExtractJson(raw) ?? raw.Trim();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var name = root.GetProperty("name").GetString()?.Trim();
        var content = root.GetProperty("content").GetString()?.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(content))
            throw new InvalidOperationException("AI 未返回有效的 SKILL 内容。");

        var tags = root.TryGetProperty("tags", out var tagsEl) ? tagsEl.GetString()?.Trim() : null;
        return new GeneratedPrototypeSkillDraft(name, PrototypeSkillDefaults.EnsureConstraints(content), tags);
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

    private static PrototypeSkillItem ToItem(PrototypeSkillEntity entity) => new(
        entity.Id,
        entity.Name,
        entity.Content,
        entity.Tags,
        entity.IsSystemDefault,
        entity.CreatedAt,
        entity.UpdatedAt);
}
