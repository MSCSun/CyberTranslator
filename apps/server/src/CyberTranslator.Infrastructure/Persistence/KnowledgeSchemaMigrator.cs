using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

/// <summary>
/// SqlSugar InitTables 不会给已有表加列；知识库图谱 / 父子块 / 多模态 / 类别字段需显式迁移。
/// </summary>
public static class KnowledgeSchemaMigrator
{
    public const string UncategorizedName = "未分类";
    public const string UncategorizedCode = "uncategorized";

    public static void Apply(ISqlSugarClient db)
    {
        if (!db.DbMaintenance.IsAnyTable("KnowledgeSpace", false)) return;

        EnsureColumn(db, "KnowledgeSpace", "OntologyCode", "nvarchar(80) NULL");

        if (!db.DbMaintenance.IsAnyTable("KnowledgeSource", false)) return;

        EnsureColumn(db, "KnowledgeSource", "GraphExtractStatus",
            "int NOT NULL CONSTRAINT DF_KnowledgeSource_GraphExtractStatus DEFAULT 0");
        EnsureColumn(db, "KnowledgeSource", "GraphEntityCount",
            "int NOT NULL CONSTRAINT DF_KnowledgeSource_GraphEntityCount DEFAULT 0");
        EnsureColumn(db, "KnowledgeSource", "GraphRelationCount",
            "int NOT NULL CONSTRAINT DF_KnowledgeSource_GraphRelationCount DEFAULT 0");
        EnsureColumn(db, "KnowledgeSource", "ParseEngine", "nvarchar(40) NULL");
        EnsureColumn(db, "KnowledgeSource", "PrimaryModality", "nvarchar(40) NULL");
        EnsureColumn(db, "KnowledgeSource", "CategoryId", "uniqueidentifier NULL");

        if (!db.DbMaintenance.IsAnyTable("KnowledgeChunk", false)) return;

        EnsureColumn(db, "KnowledgeChunk", "ParentChunkId", "uniqueidentifier NULL");
        EnsureColumn(db, "KnowledgeChunk", "ChunkRole", "nvarchar(20) NULL");
        EnsureColumn(db, "KnowledgeChunk", "Modality", "nvarchar(40) NULL");
        EnsureColumn(db, "KnowledgeChunk", "Lane", "nvarchar(40) NULL");
        EnsureColumn(db, "KnowledgeChunk", "HeadingPath", "nvarchar(500) NULL");
        EnsureColumn(db, "KnowledgeChunk", "Page", "int NULL");
        EnsureColumn(db, "KnowledgeChunk", "Slide", "int NULL");
        EnsureColumn(db, "KnowledgeChunk", "StartMs", "int NULL");
        EnsureColumn(db, "KnowledgeChunk", "EndMs", "int NULL");
        EnsureColumn(db, "KnowledgeChunk", "AssetPath", "nvarchar(1000) NULL");
        EnsureColumn(db, "KnowledgeChunk", "BBoxJson", "nvarchar(max) NULL");
        EnsureColumn(db, "KnowledgeChunk", "ProvenanceLabel", "nvarchar(500) NULL");
        EnsureColumn(db, "KnowledgeChunk", "MmVectorId", "nvarchar(100) NULL");

        if (db.DbMaintenance.IsAnyTable("KnowledgeDocument", false))
            EnsureColumn(db, "KnowledgeDocument", "CategoryId", "uniqueidentifier NULL");

        if (db.DbMaintenance.IsAnyTable("KnowledgeCrawlSite", false))
            EnsureColumn(db, "KnowledgeCrawlSite", "CategoryId", "uniqueidentifier NULL");

        MigrateLegacyCategories(db);
    }

    /// <summary>为各空间种子「未分类」，并把无 CategoryId 的文档/来源挂上去；旧内容形态分类写入 Tags。</summary>
    private static void MigrateLegacyCategories(ISqlSugarClient db)
    {
        if (!db.DbMaintenance.IsAnyTable("KnowledgeCategory", false)) return;

        var spaces = db.Queryable<KnowledgeSpaceEntity>().ToList();
        var oldBuckets = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "技术文档", "法规", "教程", "素材", "其他"
        };

        foreach (var space in spaces)
        {
            var uncategorized = EnsureUncategorized(db, space.UserId, space.Id);

            var docs = db.Queryable<KnowledgeDocumentEntity>()
                .Where(d => d.SpaceId == space.Id && d.CategoryId == null)
                .ToList();
            foreach (var doc in docs)
            {
                var shape = doc.Category;
                if (!string.IsNullOrWhiteSpace(shape) && oldBuckets.Contains(shape))
                {
                    doc.TagsJson = MergeShapeTag(doc.TagsJson, shape);
                }

                doc.CategoryId = uncategorized.Id;
                doc.Category = UncategorizedName;
                doc.UpdatedAt = DateTime.UtcNow;
                db.Updateable(doc).ExecuteCommand();
            }

            var sources = db.Queryable<KnowledgeSourceEntity>()
                .Where(s => s.SpaceId == space.Id && s.CategoryId == null)
                .ToList();
            foreach (var source in sources)
            {
                source.CategoryId = uncategorized.Id;
                source.UpdatedAt = DateTime.UtcNow;
                db.Updateable(source).ExecuteCommand();
            }

            if (db.DbMaintenance.IsAnyTable("KnowledgeCrawlSite", false))
            {
                var sites = db.Queryable<KnowledgeCrawlSiteEntity>()
                    .Where(c => c.SpaceId == space.Id && c.CategoryId == null)
                    .ToList();
                foreach (var site in sites)
                {
                    site.CategoryId = uncategorized.Id;
                    db.Updateable(site).ExecuteCommand();
                }
            }
        }
    }

    public static KnowledgeCategoryEntity EnsureUncategorized(ISqlSugarClient db, Guid userId, Guid spaceId)
    {
        var existing = db.Queryable<KnowledgeCategoryEntity>()
            .Where(c => c.SpaceId == spaceId &&
                        (c.Code == UncategorizedCode || c.Name == UncategorizedName))
            .ToList()
            .FirstOrDefault();
        if (existing is not null) return existing;

        var entity = new KnowledgeCategoryEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SpaceId = spaceId,
            Name = UncategorizedName,
            Code = UncategorizedCode,
            Sort = 0,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        db.Insertable(entity).ExecuteCommand();
        return entity;
    }

    private static string MergeShapeTag(string? tagsJson, string shape)
    {
        var tag = $"形态:{shape}";
        try
        {
            var list = string.IsNullOrWhiteSpace(tagsJson)
                ? new List<string>()
                : System.Text.Json.JsonSerializer.Deserialize<List<string>>(tagsJson) ?? new List<string>();
            if (list.All(t => !string.Equals(t, tag, StringComparison.OrdinalIgnoreCase)))
                list.Insert(0, tag);
            return System.Text.Json.JsonSerializer.Serialize(list);
        }
        catch
        {
            return System.Text.Json.JsonSerializer.Serialize(new[] { tag });
        }
    }

    private static void EnsureColumn(ISqlSugarClient db, string table, string column, string definition)
    {
        if (db.DbMaintenance.IsAnyColumn(table, column, false)) return;
        db.Ado.ExecuteCommand($"ALTER TABLE [{table}] ADD [{column}] {definition}");
    }
}

