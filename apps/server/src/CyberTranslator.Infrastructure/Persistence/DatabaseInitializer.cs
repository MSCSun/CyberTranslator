using CyberTranslator.Core.Persistence;
using CyberTranslator.Infrastructure.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SqlSugar;

namespace CyberTranslator.Infrastructure.Persistence;

public sealed class DatabaseInitializer : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DatabaseInitializer> _logger;

    public DatabaseInitializer(IServiceProvider serviceProvider, ILogger<DatabaseInitializer> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ISqlSugarClient>();

        try
        {
            db.DbMaintenance.CreateDatabase();
            NovelSchemaMigrator.Apply(db);
            // 必须先于 User InitTables：给已有数据表加 IsGuest（带 DEFAULT），并创建 GuestAccessSettings
            GuestSchemaMigrator.Apply(db);
            db.CodeFirst.InitTables<UserEntity, UserPreferenceEntity, TranslationRecordEntity, TranslationFeedbackEntity, CommonPhraseEntity>();
            db.CodeFirst.InitTables<UserFaceEntity>();
            db.CodeFirst.InitTables<RefreshTokenEntity>();
            db.CodeFirst.InitTables<EmailVerificationEntity>();
            db.CodeFirst.InitTables<UserLoginSessionEntity>();
            db.CodeFirst.InitTables<SystemOperationLogEntity>();
            db.CodeFirst.InitTables<NovelEntity, NovelCharacterEntity, NovelCharacterRelationEntity, NovelChapterEntity, NovelContentEntity>();
            db.CodeFirst.InitTables<NovelAnalysisEntity, NovelVolumeEntity, NovelGenerationJobEntity, NovelExportEntity>();
            db.CodeFirst.InitTables<NovelReferenceChapterEntity>();
            db.CodeFirst.InitTables<ModelProviderEntity, ModelRequestLogEntity>();
            db.CodeFirst.InitTables<RoleEntity, PermissionEntity, RolePermissionEntity, UserRoleEntity>();
            db.CodeFirst.InitTables<GuestAccessSettingsEntity>();
            db.CodeFirst.InitTables<AssistantSessionEntity, AssistantMessageEntity>();
            db.CodeFirst.InitTables<ShortStorySkillEntity>();
            db.CodeFirst.InitTables<ShortStoryBatchRunEntity, ShortStoryBatchItemEntity>();
            db.CodeFirst.InitTables<MusicProjectEntity, MusicTrackEntity, MusicGenerationJobEntity, MusicProviderEntity, MusicSkillEntity>();
            db.CodeFirst.InitTables<DramaProjectEntity, DramaEpisodeEntity, DramaShotEntity, DramaGenerationJobEntity>();
            db.CodeFirst.InitTables<DramaProviderEntity, DramaSkillEntity>();
            db.CodeFirst.InitTables<PublishPlatformCredentialEntity, PublishPlatformBindingEntity, PublishPlatformTaskEntity>();
            db.CodeFirst.InitTables<PrototypeProjectEntity, PrototypeGenerationEntity, PrototypeEventEntity, PrototypeSkillEntity>();
            db.CodeFirst.InitTables<ExternalAgentJobEntity, ExternalAgentSettingsEntity>();
            db.CodeFirst.InitTables<KnowledgeSpaceEntity, KnowledgeSourceEntity, KnowledgeDocumentEntity>();
            db.CodeFirst.InitTables<KnowledgeChunkEntity, KnowledgeJobEntity, KnowledgeCrawlSiteEntity>();
            db.CodeFirst.InitTables<KnowledgeCategoryEntity>();
            db.CodeFirst.InitTables<KnowledgeChatSessionEntity, KnowledgeChatMessageEntity>();
            db.CodeFirst.InitTables<KnowledgeOntologyEntity, KnowledgeExtractJobEntity, KnowledgeEntityNode, KnowledgeRelationEdge>();
            KnowledgeSchemaMigrator.Apply(db);
            FanqieSchemaMigrator.EnsureTables(db);
            QimaoSchemaMigrator.EnsureTables(db);

            var seedHook = scope.ServiceProvider.GetRequiredService<IDatabaseSeedHook>();
            seedHook.EnsureSeededAsync(cancellationToken).GetAwaiter().GetResult();

            _logger.LogInformation("SqlServer database and core tables are ready (including Fanqie and Qimao tables).");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Database initialization skipped or failed. The API can still start, but persistence endpoints may fail until SqlServer is available.");
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
