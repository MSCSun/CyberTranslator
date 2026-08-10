using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

/// <summary>
/// SqlSugar InitTables 给已有非空表加 bit NOT NULL 会失败（缺 DEFAULT）。
/// 须在 InitTables&lt;UserEntity&gt; 之前用带 DEFAULT 的 ALTER 加列，并确保 GuestAccessSettings 表存在。
/// </summary>
internal static class GuestSchemaMigrator
{
    public static void Apply(ISqlSugarClient db)
    {
        if (db.DbMaintenance.IsAnyTable("User", false))
        {
            EnsureColumn(db, "User", "IsGuest",
                "bit NOT NULL CONSTRAINT DF_User_IsGuest DEFAULT 0");
            EnsureColumn(db, "User", "GuestExpiresAt", "datetime2 NULL");
        }

        db.CodeFirst.InitTables<GuestAccessSettingsEntity>();
        EnsureGuestAccessDefaultRow(db);
    }

    private static void EnsureColumn(ISqlSugarClient db, string table, string column, string definition)
    {
        if (db.DbMaintenance.IsAnyColumn(table, column, false)) return;
        db.Ado.ExecuteCommand($"ALTER TABLE [{table}] ADD [{column}] {definition}");
    }

    private static void EnsureGuestAccessDefaultRow(ISqlSugarClient db)
    {
        if (!db.DbMaintenance.IsAnyTable("GuestAccessSettings", false)) return;
        var exists = db.Queryable<GuestAccessSettingsEntity>().Any(x => x.Id == "default");
        if (exists) return;

        db.Insertable(new GuestAccessSettingsEntity
        {
            Id = "default",
            Enabled = true,
            UpdatedAt = DateTime.UtcNow
        }).ExecuteCommand();
    }
}

