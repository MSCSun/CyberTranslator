using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

/// <summary>
/// 为已有数据的表安全添加新列（SQL Server 非空列必须带 DEFAULT）。
/// </summary>
internal static class NovelSchemaMigrator
{
    public static void Apply(ISqlSugarClient db)
    {
        if (db.DbMaintenance.IsAnyTable("Novel", false))
        {
            EnsureColumn(db, "Novel", "ProjectType", "int NOT NULL CONSTRAINT DF_Novel_ProjectType DEFAULT 0");
            EnsureColumn(db, "Novel", "SourceReferenceId", "uniqueidentifier NULL");
            EnsureColumn(db, "Novel", "StylePreset", "nvarchar(max) NULL");
            EnsureColumn(db, "Novel", "ParseStatus", "int NOT NULL CONSTRAINT DF_Novel_ParseStatus DEFAULT 0");
            EnsureColumn(db, "Novel", "SerialStatus", "int NOT NULL CONSTRAINT DF_Novel_SerialStatus DEFAULT 0");
            EnsureColumn(db, "Novel", "FictionFormat", "int NOT NULL CONSTRAINT DF_Novel_FictionFormat DEFAULT 0");
            EnsureColumn(db, "Novel", "AudienceGender", "int NOT NULL CONSTRAINT DF_Novel_AudienceGender DEFAULT 0");
            EnsureColumn(db, "Novel", "ContentTags", "nvarchar(500) NULL");
            EnsureColumn(db, "Novel", "MaxWordCount", "int NOT NULL CONSTRAINT DF_Novel_MaxWordCount DEFAULT 10000");
        }

        if (db.DbMaintenance.IsAnyTable("NovelCharacter", false))
        {
            EnsureColumn(db, "NovelCharacter", "SpeakingStyle", "nvarchar(max) NULL");
            EnsureColumn(db, "NovelCharacter", "HabitualActions", "nvarchar(max) NULL");
            EnsureColumn(db, "NovelCharacter", "Relationships", "nvarchar(max) NULL");
            EnsureColumn(db, "NovelCharacter", "PlotState", "nvarchar(max) NULL");
            EnsureColumn(db, "NovelCharacter", "MdFilePath", "nvarchar(500) NULL");
            EnsureColumn(db, "NovelCharacter", "IsFromReference", "bit NOT NULL CONSTRAINT DF_NovelCharacter_IsFromReference DEFAULT 0");
            WidenColumn(db, "NovelCharacter", "Name", "nvarchar(200) NOT NULL");
            WidenColumn(db, "NovelCharacter", "Alias", "nvarchar(200) NULL");
            WidenColumn(db, "NovelCharacter", "Role", "nvarchar(100) NULL");
        }

        if (db.DbMaintenance.IsAnyTable("ModelProvider", false))
        {
            EnsureColumn(db, "ModelProvider", "Purpose", "nvarchar(30) NOT NULL CONSTRAINT DF_ModelProvider_Purpose DEFAULT 'Writing'");
        }

        if (db.DbMaintenance.IsAnyTable("PublishPlatformCredential", false)
            && db.DbMaintenance.IsAnyColumn("PublishPlatformCredential", "ExpiresAt", false))
        {
            WidenColumn(db, "PublishPlatformCredential", "ExpiresAt", "datetime2 NULL");
        }

        if (db.DbMaintenance.IsAnyTable("ShortStoryBatchRun", false))
        {
            EnsureNullableDateTime(db, "ShortStoryBatchRun", "UpdatedAt");
            EnsureNullableDateTime(db, "ShortStoryBatchRun", "StartedAt");
            EnsureNullableDateTime(db, "ShortStoryBatchRun", "CompletedAt");
        }

        if (db.DbMaintenance.IsAnyTable("ShortStoryBatchItem", false))
        {
            EnsureNullableDateTime(db, "ShortStoryBatchItem", "UpdatedAt");
            EnsureNullableDateTime(db, "ShortStoryBatchItem", "CompletedAt");
            EnsureNullableGuid(db, "ShortStoryBatchItem", "NovelId");
            EnsureNullableGuid(db, "ShortStoryBatchItem", "ChapterId");
        }
    }

    private static void EnsureNullableGuid(ISqlSugarClient db, string table, string column)
    {
        if (!db.DbMaintenance.IsAnyColumn(table, column, false)) return;
        WidenColumn(db, table, column, "uniqueidentifier NULL");
    }

    private static void EnsureNullableDateTime(ISqlSugarClient db, string table, string column)
    {
        if (!db.DbMaintenance.IsAnyColumn(table, column, false)) return;
        WidenColumn(db, table, column, "datetime2 NULL");
    }

    private static void EnsureColumn(ISqlSugarClient db, string table, string column, string definition)
    {
        if (db.DbMaintenance.IsAnyColumn(table, column, false)) return;
        db.Ado.ExecuteCommand($"ALTER TABLE [{table}] ADD [{column}] {definition}");
    }

    private static void WidenColumn(ISqlSugarClient db, string table, string column, string definition)
    {
        if (!db.DbMaintenance.IsAnyColumn(table, column, false)) return;
        db.Ado.ExecuteCommand($"ALTER TABLE [{table}] ALTER COLUMN [{column}] {definition}");
    }
}

