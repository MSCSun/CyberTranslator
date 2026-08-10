using CyberTranslator.Core.Persistence;
using CyberTranslator.Infrastructure.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public static class SqlSugarSetup
{
    public static IServiceCollection AddSqlSugarPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("SqlServer")
            ?? throw new InvalidOperationException("缺少 ConnectionStrings:SqlServer 配置。");

        services.AddScoped<ISqlSugarClient>(_ => new SqlSugarClient(new ConnectionConfig
        {
            ConnectionString = connectionString,
            DbType = DbType.SqlServer,
            IsAutoCloseConnection = true,
            InitKeyType = InitKeyType.Attribute
        }));

        services.AddHostedService<DatabaseInitializer>();
        return services;
    }
}
