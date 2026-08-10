using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

internal static class FanqieSchemaMigrator
{
    public static void EnsureTables(ISqlSugarClient db)
    {
        db.CodeFirst.InitTables<FanqieCredentialEntity, FanqieBookBindingEntity, FanqiePublishTaskEntity>();
        if (db.DbMaintenance.IsAnyTable("FanqieBookBinding", false))
        {
            EnsureColumn(db, "FanqieBookBinding", "ContentKind", "int NOT NULL CONSTRAINT DF_FanqieBookBinding_ContentKind DEFAULT 0");
        }
    }

    private static void EnsureColumn(ISqlSugarClient db, string table, string column, string definition)
    {
        if (db.DbMaintenance.IsAnyColumn(table, column, false)) return;
        db.Ado.ExecuteCommand($"ALTER TABLE [{table}] ADD [{column}] {definition}");
    }
}

