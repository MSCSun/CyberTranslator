using CyberTranslator.Infrastructure.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace CyberTranslator.Infrastructure.Persistence;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSqlSugarStores(this IServiceCollection services)
    {
        services.AddScoped<IUserStore, SqlSugarUserStore>();
        services.AddScoped<IUserFaceStore, SqlSugarUserFaceStore>();
        services.AddScoped<ITranslationRecordStore, SqlSugarTranslationRecordStore>();
        services.AddScoped<ICommonPhraseStore, SqlSugarCommonPhraseStore>();
        services.AddScoped<IModelProviderStore, SqlSugarModelProviderStore>();
        services.AddScoped<INovelStore, SqlSugarNovelStore>();
        services.AddScoped<IAssistantStore, SqlSugarAssistantStore>();
        services.AddScoped<IShortStorySkillStore, SqlSugarShortStorySkillStore>();
        services.AddScoped<IShortStoryBatchStore, SqlSugarShortStoryBatchStore>();
        services.AddScoped<IMusicSkillStore, SqlSugarMusicSkillStore>();
        services.AddScoped<IMusicStore, SqlSugarMusicStore>();
        services.AddScoped<IDramaStore, SqlSugarDramaStore>();
        services.AddScoped<IDramaSkillStore, SqlSugarDramaSkillStore>();
        services.AddScoped<IFanqieStore, SqlSugarFanqieStore>();
        services.AddScoped<IQimaoStore, SqlSugarQimaoStore>();
        services.AddScoped<IPublishPlatformStore, SqlSugarPublishPlatformStore>();
        services.AddScoped<IPrototypeSkillStore, SqlSugarPrototypeSkillStore>();
        services.AddScoped<IKnowledgeChatStore, SqlSugarKnowledgeChatStore>();
        return services;
    }
}
