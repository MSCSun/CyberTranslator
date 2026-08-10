using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Business.Knowledge.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Infrastructure.Persistence;
using CyberTranslator.Business.Knowledge.Models;
using SqlSugar;

namespace CyberTranslator.Business.Knowledge.Services;

public sealed partial class KnowledgeService
{
    public async Task<IReadOnlyList<KnowledgeCategoryItem>> ListCategoriesAsync(
        Guid userId, Guid spaceId, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        await EnsureUncategorizedAsync(userId, spaceId, ct);
        var list = await _db.Queryable<KnowledgeCategoryEntity>()
            .Where(c => c.UserId == userId && c.SpaceId == spaceId)
            .OrderBy(c => c.Sort)
            .OrderBy(c => c.CreatedAt)
            .ToListAsync();
        return await MapCategoriesAsync(list, ct);
    }

    public async Task<KnowledgeCategoryItem> CreateCategoryAsync(
        Guid userId, Guid spaceId, CreateKnowledgeCategoryRequest request, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        await EnsureUncategorizedAsync(userId, spaceId, ct);

        var name = (request.Name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("类别名称不能为空。");
        if (name.Length > 100)
            throw new InvalidOperationException("类别名称过长。");

        var dup = await _db.Queryable<KnowledgeCategoryEntity>()
            .AnyAsync(c => c.SpaceId == spaceId && c.Name == name);
        if (dup)
            throw new InvalidOperationException("同空间下类别名称已存在。");

        var maxSort = await _db.Queryable<KnowledgeCategoryEntity>()
            .Where(c => c.SpaceId == spaceId)
            .MaxAsync(c => c.Sort);
        var entity = new KnowledgeCategoryEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SpaceId = spaceId,
            Name = name,
            Code = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim(),
            Sort = request.Sort ?? (maxSort + 10),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        await _db.Insertable(entity).ExecuteCommandAsync();
        return (await MapCategoriesAsync([entity], ct))[0];
    }

    public async Task<KnowledgeCategoryItem?> UpdateCategoryAsync(
        Guid userId, Guid spaceId, Guid categoryId, UpdateKnowledgeCategoryRequest request, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        var entity = await _db.Queryable<KnowledgeCategoryEntity>()
            .FirstAsync(c => c.Id == categoryId && c.UserId == userId && c.SpaceId == spaceId);
        if (entity is null) return null;

        var isUncategorized = string.Equals(entity.Code, KnowledgeSchemaMigrator.UncategorizedCode, StringComparison.OrdinalIgnoreCase)
            || string.Equals(entity.Name, KnowledgeSchemaMigrator.UncategorizedName, StringComparison.Ordinal);

        if (request.Name is not null)
        {
            var name = request.Name.Trim();
            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidOperationException("类别名称不能为空。");
            if (isUncategorized && !string.Equals(name, KnowledgeSchemaMigrator.UncategorizedName, StringComparison.Ordinal))
                throw new InvalidOperationException("系统类别「未分类」不可重命名。");
            var dup = await _db.Queryable<KnowledgeCategoryEntity>()
                .AnyAsync(c => c.SpaceId == spaceId && c.Name == name && c.Id != categoryId);
            if (dup)
                throw new InvalidOperationException("同空间下类别名称已存在。");
            var oldName = entity.Name;
            entity.Name = name;
            if (!string.Equals(oldName, name, StringComparison.Ordinal))
            {
                var docs = await _db.Queryable<KnowledgeDocumentEntity>()
                    .Where(d => d.CategoryId == categoryId)
                    .ToListAsync();
                foreach (var d in docs)
                {
                    d.Category = name;
                    d.UpdatedAt = DateTime.UtcNow;
                    await _db.Updateable(d).ExecuteCommandAsync();
                }
            }
        }

        if (request.Code is not null && !isUncategorized)
            entity.Code = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim();
        if (request.Sort is int sort)
            entity.Sort = sort;
        if (request.IsActive is bool active)
        {
            if (isUncategorized && !active)
                throw new InvalidOperationException("系统类别「未分类」不可停用。");
            entity.IsActive = active;
        }

        entity.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(entity).ExecuteCommandAsync();
        return (await MapCategoriesAsync([entity], ct))[0];
    }

    public async Task<bool> DeleteCategoryAsync(Guid userId, Guid spaceId, Guid categoryId, CancellationToken ct)
    {
        await RequireSpaceAsync(userId, spaceId, ct);
        var entity = await _db.Queryable<KnowledgeCategoryEntity>()
            .FirstAsync(c => c.Id == categoryId && c.UserId == userId && c.SpaceId == spaceId);
        if (entity is null) return false;

        if (string.Equals(entity.Code, KnowledgeSchemaMigrator.UncategorizedCode, StringComparison.OrdinalIgnoreCase)
            || string.Equals(entity.Name, KnowledgeSchemaMigrator.UncategorizedName, StringComparison.Ordinal))
            throw new InvalidOperationException("系统类别「未分类」不可删除。");

        var docCount = await _db.Queryable<KnowledgeDocumentEntity>()
            .CountAsync(d => d.CategoryId == categoryId);
        if (docCount > 0)
            throw new InvalidOperationException($"该类下仍有 {docCount} 份文档，请先迁移类别后再删除。");

        var sourceCount = await _db.Queryable<KnowledgeSourceEntity>()
            .CountAsync(s => s.CategoryId == categoryId);
        if (sourceCount > 0)
            throw new InvalidOperationException($"该类下仍有 {sourceCount} 个来源，请先迁移类别后再删除。");

        await _db.Deleteable(entity).ExecuteCommandAsync();
        return true;
    }

    public async Task<KnowledgeSourceItem> UpdateSourceCategoryAsync(
        Guid userId, Guid sourceId, UpdateKnowledgeSourceCategoryRequest request, CancellationToken ct)
    {
        var source = await _db.Queryable<KnowledgeSourceEntity>()
            .FirstAsync(s => s.Id == sourceId && s.UserId == userId)
            ?? throw new InvalidOperationException("来源不存在。");
        var cat = await RequireCategoryAsync(userId, source.SpaceId, request.CategoryId, ct);
        source.CategoryId = cat.Id;
        source.Status = KnowledgeSourceStatus.Pending;
        source.LastError = null;
        source.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(source).ExecuteCommandAsync();

        var docs = await _db.Queryable<KnowledgeDocumentEntity>()
            .Where(d => d.SourceId == source.Id)
            .ToListAsync();
        foreach (var doc in docs)
        {
            doc.CategoryId = cat.Id;
            doc.Category = cat.Name;
            doc.UpdatedAt = DateTime.UtcNow;
            await _db.Updateable(doc).ExecuteCommandAsync();
        }

        // 刷新 Qdrant payload.category
        await EnqueueIngestJobAsync(userId, source.SpaceId, source.Id, ct, KnowledgeJobType.Reindex);

        return await MapSourceAsync(source, ct);
    }

    private async Task EnsureUncategorizedAsync(Guid userId, Guid spaceId, CancellationToken ct)
    {
        await EnsureUncategorizedEntityAsync(userId, spaceId, ct);
    }

    private Task<KnowledgeCategoryEntity> EnsureUncategorizedEntityAsync(Guid userId, Guid spaceId, CancellationToken ct)
    {
        _ = ct;
        return Task.FromResult(KnowledgeSchemaMigrator.EnsureUncategorized(_db, userId, spaceId));
    }

    private async Task<KnowledgeCategoryEntity> RequireCategoryAsync(
        Guid userId, Guid spaceId, Guid categoryId, CancellationToken ct, bool requireActive = true)
    {
        await EnsureUncategorizedAsync(userId, spaceId, ct);
        var cat = await _db.Queryable<KnowledgeCategoryEntity>()
            .FirstAsync(c => c.Id == categoryId && c.UserId == userId && c.SpaceId == spaceId);
        if (cat is null)
            throw new InvalidOperationException("类别不存在或不属于当前知识空间。");
        if (requireActive && !cat.IsActive)
            throw new InvalidOperationException("类别已停用，请选择其他类别。");
        return cat;
    }

    private async Task<List<KnowledgeCategoryItem>> MapCategoriesAsync(
        List<KnowledgeCategoryEntity> list, CancellationToken ct)
    {
        _ = ct;
        var result = new List<KnowledgeCategoryItem>();
        foreach (var c in list)
        {
            var count = await _db.Queryable<KnowledgeDocumentEntity>()
                .CountAsync(d => d.CategoryId == c.Id);
            result.Add(new KnowledgeCategoryItem(
                c.Id, c.SpaceId, c.Name, c.Code, c.Sort, c.IsActive, count, c.CreatedAt, c.UpdatedAt));
        }

        return result;
    }
}
