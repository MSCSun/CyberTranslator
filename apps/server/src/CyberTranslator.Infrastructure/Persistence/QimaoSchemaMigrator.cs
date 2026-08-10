using CyberTranslator.Infrastructure.Entities;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

internal static class QimaoSchemaMigrator
{
    public static void EnsureTables(ISqlSugarClient db)
    {
        db.CodeFirst.InitTables<QimaoCredentialEntity, QimaoBookBindingEntity, QimaoPublishTaskEntity>();
    }
}

