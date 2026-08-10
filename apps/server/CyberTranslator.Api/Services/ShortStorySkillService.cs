using CyberTranslator.Core.Llm;
using System.Text.Json;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;

namespace CyberTranslator.Api.Services;

public interface IShortStorySkillService
{
    Task EnsureDefaultSkillAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<ShortStorySkillItem>> ListAsync(Guid userId, string? tagFilter = null, CancellationToken ct = default);
    Task<ShortStorySkillItem?> GetAsync(Guid userId, Guid id, CancellationToken ct = default);
    Task<ShortStorySkillItem> CreateAsync(Guid userId, CreateShortStorySkillRequest request, CancellationToken ct = default);
    Task<ShortStorySkillItem?> UpdateAsync(Guid userId, Guid id, UpdateShortStorySkillRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct = default);
    Task<GeneratedShortStorySkillDraft> GenerateFromHintAsync(Guid userId, string hint, CancellationToken ct = default);
    Task<ShortStorySkillCombinePreviewResult> CombinePreviewAsync(Guid userId, ShortStorySkillCombinePreviewRequest request, CancellationToken ct = default);
    Task<string> ResolveCombinedSkillContentAsync(Guid userId, IReadOnlyList<Guid>? skillIds, CancellationToken ct = default);
}

public sealed class ShortStorySkillService : IShortStorySkillService
{
    private readonly IShortStorySkillStore _store;
    private readonly ModelRouter _router;

    public ShortStorySkillService(IShortStorySkillStore store, ModelRouter router)
    {
        _store = store;
        _router = router;
    }

    public async Task EnsureDefaultSkillAsync(Guid userId, CancellationToken ct = default)
    {
        if (await _store.AnyForUserAsync(userId)) return;

        var now = DateTime.UtcNow;
        await _store.CreateAsync(new ShortStorySkillEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = ShortStorySkillDefaults.DefaultName,
            Content = ShortStorySkillDefaults.DefaultContent,
            Tags = "系统,默认",
            IsSystemDefault = true,
            CreatedAt = now,
            UpdatedAt = now
        });
    }

    public async Task<IReadOnlyList<ShortStorySkillItem>> ListAsync(Guid userId, string? tagFilter = null, CancellationToken ct = default)
    {
        await EnsureDefaultSkillAsync(userId, ct);
        var items = await _store.ListAsync(userId, tagFilter);
        return items.Select(ToItem).ToList();
    }

    public async Task<ShortStorySkillItem?> GetAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        var entity = await _store.FindByIdAsync(userId, id);
        return entity is null ? null : ToItem(entity);
    }

    public async Task<ShortStorySkillItem> CreateAsync(Guid userId, CreateShortStorySkillRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new InvalidOperationException("SKILL 名称不能为空。");
        if (string.IsNullOrWhiteSpace(request.Content))
            throw new InvalidOperationException("SKILL 内容不能为空。");

        var now = DateTime.UtcNow;
        var entity = new ShortStorySkillEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = request.Name.Trim(),
            Content = request.Content.Trim(),
            Tags = request.Tags?.Trim(),
            IsSystemDefault = false,
            CreatedAt = now,
            UpdatedAt = now
        };
        await _store.CreateAsync(entity);
        return ToItem(entity);
    }

    public async Task<ShortStorySkillItem?> UpdateAsync(Guid userId, Guid id, UpdateShortStorySkillRequest request, CancellationToken ct = default)
    {
        var entity = await _store.FindByIdAsync(userId, id);
        if (entity is null) return null;
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Content))
            throw new InvalidOperationException("SKILL 名称和内容不能为空。");

        entity.Name = request.Name.Trim();
        entity.Content = request.Content.Trim();
        entity.Tags = request.Tags?.Trim();
        entity.UpdatedAt = DateTime.UtcNow;
        await _store.UpdateAsync(entity);
        return ToItem(entity);
    }

    public async Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        return await _store.DeleteAsync(userId, id);
    }

    public async Task<GeneratedShortStorySkillDraft> GenerateFromHintAsync(Guid userId, string hint, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(hint))
            throw new InvalidOperationException("请用一句话描述你想要的短篇写作风格或创作方向。");

        const string jsonExample =
            "{\"name\":\"技能名称\",\"tags\":\"乡土,魔幻现实\",\"content\":\"# 创作定位\\n...\\n\\n## 开篇钩子 · 强吸引力\\n...\\n\\n## 正文节奏 · 紧凑推进\\n...\\n\\n## 反转设计 · 强冲击\\n...\\n\\n## 人物与对话\\n...\\n\\n## 去 AI 味 · 行文硬约束\\n...\"}";
        var prompt = $"""
            你是资深短篇小说编辑与写作教练。
            用户希望创建一个可复用的「短篇创作 SKILL」（Markdown 写作规范模板），需求如下：
            {hint.Trim()}

            请把用户需求落实为可执行的写作约束，不要写成空泛文学评论。
            若用户提到仿写某位作家/流派/题材，提炼其可操作的技法（句式、节奏、意象、视角、对话、叙事策略），写成条目化规则。

            Markdown SKILL 必须包含以下章节（标题可微调但语义保留）：
            1. # 创作定位（风格、题材、读者感受）
            2. ## 开篇钩子 · 强吸引力（第一句/前 150 字怎么写）
            3. ## 正文节奏 · 紧凑推进
            4. ## 反转设计 · 强冲击（短篇至少 2 次有效反转的落地方式）
            5. ## 人物与对话
            6. ## 去 AI 味 · 行文硬约束（禁用句式、心理描写方式等）
            7. ## 爽点 · 代入感（可选，若与需求相关则写）

            同时给出 skill 名称（4-16 字）和 tags（逗号分隔，含风格/题材关键词）。
            严格输出 JSON，不要 markdown 代码块：
            {jsonExample}
            """;

        var resolved = await _router.ResolveWithInfoAsync(userId, ModelPurpose.Writing, ct);
        var raw = await resolved.Client.SendAsync(prompt, true, ct, resolved.ModelName);
        return ParseGeneratedSkill(raw);
    }

    public async Task<ShortStorySkillCombinePreviewResult> CombinePreviewAsync(
        Guid userId, ShortStorySkillCombinePreviewRequest request, CancellationToken ct = default)
    {
        var combined = await ResolveCombinedSkillContentAsync(userId, request.SkillIds, ct);
        return new ShortStorySkillCombinePreviewResult(combined);
    }

    public async Task<string> ResolveCombinedSkillContentAsync(
        Guid userId, IReadOnlyList<Guid>? skillIds, CancellationToken ct = default)
    {
        await EnsureDefaultSkillAsync(userId, ct);
        if (skillIds is null || skillIds.Count == 0)
        {
            var defaults = await _store.ListAsync(userId);
            var system = defaults.FirstOrDefault(x => x.IsSystemDefault);
            return ShortStorySkillDefaults.EnsureConstraints(
                system?.Content ?? ShortStorySkillDefaults.DefaultContent);
        }

        var skills = await _store.ListByIdsAsync(userId, skillIds.ToList());
        if (skills.Count == 0)
            throw new InvalidOperationException("未找到有效的短篇 SKILL。");

        var ordered = skillIds
            .Select(id => skills.FirstOrDefault(s => s.Id == id))
            .Where(s => s is not null)
            .Select(s => s!.Content)
            .ToList();

        return ShortStorySkillDefaults.EnsureConstraints(
            ShortStorySkillDefaults.CombineSkillContents(ordered));
    }

    private static GeneratedShortStorySkillDraft ParseGeneratedSkill(string raw)
    {
        var json = ExtractJson(raw) ?? raw.Trim();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var name = root.GetProperty("name").GetString()?.Trim();
        var content = root.GetProperty("content").GetString()?.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(content))
            throw new InvalidOperationException("AI 未返回有效的 SKILL 内容。");

        var tags = root.TryGetProperty("tags", out var tagsEl) ? tagsEl.GetString()?.Trim() : null;
        return new GeneratedShortStorySkillDraft(name, ShortStorySkillDefaults.EnsureConstraints(content), tags);
    }

    private static string? ExtractJson(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        return text[start..(end + 1)];
    }

    private static ShortStorySkillItem ToItem(ShortStorySkillEntity e) => new(
        e.Id, e.Name, e.Content, e.Tags, e.IsSystemDefault, e.CreatedAt, e.UpdatedAt);
}
