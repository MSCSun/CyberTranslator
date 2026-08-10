using System.Text;
using CyberTranslator.Api.Authorization;
using CyberTranslator.Api.Hubs;
using CyberTranslator.Api.Options;
using CyberTranslator.Api.Services;
using CyberTranslator.Api.Services.Fanqie;
using CyberTranslator.Api.Services.Publish;
using CyberTranslator.Api.Services.Publish.WeChatMp;
using CyberTranslator.Api.Services.Qimao;
using CyberTranslator.Api.Services.Music;
using CyberTranslator.Api.Services.Music.Providers;
using CyberTranslator.Api.Services.Drama;
using CyberTranslator.Api.Services.Drama.Providers;
using CyberTranslator.Api.Services.Prototype;
using CyberTranslator.Api.Services.ShortStoryBatch;
using CyberTranslator.Api.Services.ExternalAgent;
using CyberTranslator.Business.Auth.DependencyInjection;
using CyberTranslator.Business.Knowledge.DependencyInjection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<RemoteApiOptions>(builder.Configuration.GetSection(RemoteApiOptions.SectionName));
builder.Services.PostConfigure<RemoteApiOptions>(options =>
{
    RemoteApiRateGate.Shared.Configure(options.MinIntervalSeconds);
});
builder.Services.Configure<OllamaOptions>(builder.Configuration.GetSection("Ollama"));
builder.Services.Configure<QdrantOptions>(builder.Configuration.GetSection("Qdrant"));
builder.Services.Configure<NovelOptions>(builder.Configuration.GetSection("Novel"));
builder.Services.PostConfigure<NovelOptions>(options =>
{
    if (string.IsNullOrWhiteSpace(options.StorageRoot)) return;
    if (!Path.IsPathRooted(options.StorageRoot))
    {
        options.StorageRoot = Path.GetFullPath(
            Path.Combine(builder.Environment.ContentRootPath, options.StorageRoot));
    }
});

builder.Services.Configure<FanqieOptions>(builder.Configuration.GetSection(FanqieOptions.SectionName));
builder.Services.Configure<QimaoOptions>(builder.Configuration.GetSection(QimaoOptions.SectionName));
builder.Services.Configure<WeChatMpOptions>(builder.Configuration.GetSection(WeChatMpOptions.SectionName));
builder.Services.Configure<MusicOptions>(builder.Configuration.GetSection(MusicOptions.SectionName));
builder.Services.PostConfigure<MusicOptions>(options =>
{
    if (string.IsNullOrWhiteSpace(options.StorageRoot)) return;
    if (!Path.IsPathRooted(options.StorageRoot))
    {
        options.StorageRoot = Path.GetFullPath(
            Path.Combine(builder.Environment.ContentRootPath, options.StorageRoot));
    }
});
builder.Services.Configure<DramaOptions>(builder.Configuration.GetSection(DramaOptions.SectionName));
builder.Services.PostConfigure<DramaOptions>(options =>
{
    if (string.IsNullOrWhiteSpace(options.StorageRoot)) return;
    if (!Path.IsPathRooted(options.StorageRoot))
    {
        options.StorageRoot = Path.GetFullPath(
            Path.Combine(builder.Environment.ContentRootPath, options.StorageRoot));
    }
});
builder.Services.Configure<KnowledgeOptions>(builder.Configuration.GetSection(KnowledgeOptions.SectionName));
builder.Services.PostConfigure<KnowledgeOptions>(options =>
{
    if (string.IsNullOrWhiteSpace(options.StorageRoot)) return;
    if (!Path.IsPathRooted(options.StorageRoot))
    {
        options.StorageRoot = Path.GetFullPath(
            Path.Combine(builder.Environment.ContentRootPath, options.StorageRoot));
    }
});
builder.Services.Configure<ExternalAgentOptions>(builder.Configuration.GetSection(ExternalAgentOptions.SectionName));
builder.Services.PostConfigure<ExternalAgentOptions>(options =>
{
    if (string.IsNullOrWhiteSpace(options.ScriptPath))
    {
        options.ScriptPath = Path.GetFullPath(Path.Combine(
            builder.Environment.ContentRootPath,
            "..", "..", "..", "tools", "cursor_bridge", "run_job.py"));
    }
    else if (!Path.IsPathRooted(options.ScriptPath))
    {
        options.ScriptPath = Path.GetFullPath(
            Path.Combine(builder.Environment.ContentRootPath, options.ScriptPath));
    }
});

builder.Services.AddControllers(options =>
{
    options.Filters.AddService<OperationLogActionFilter>();
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSignalR(options =>
{
    options.EnableDetailedErrors = builder.Environment.IsDevelopment();
    options.ClientTimeoutInterval = TimeSpan.FromMinutes(30);
    options.KeepAliveInterval = TimeSpan.FromSeconds(15);
    options.HandshakeTimeout = TimeSpan.FromSeconds(30);
    options.AddFilter<HubUserContextFilter>();
    options.AddFilter<HubExceptionFilter>();
});
builder.Services.AddSingleton<IUserIdProvider, NameIdentifierUserIdProvider>();
builder.Services.AddHttpClient();
builder.Services.AddHttpContextAccessor();

builder.Services.AddSqlSugarPersistence(builder.Configuration);
builder.Services.AddSqlSugarStores();
builder.Services.AddScoped<IDatabaseSeedHook, RbacDatabaseSeedHook>();

builder.Services.AddHttpClient<FanqieAuthorClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(60);
});
builder.Services.AddScoped<FanqieAuthorService>();
builder.Services.AddScoped<IFanqieCredentialProtector, FanqieCredentialProtector>();
builder.Services.AddScoped<IFanqiePublishService, FanqiePublishService>();
builder.Services.AddScoped<IFanqieShortStoryProbeService, FanqieShortStoryProbeService>();
builder.Services.AddHostedService<FanqiePublishWorker>();

builder.Services.AddHttpClient<QimaoAuthorClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(60);
});
builder.Services.AddScoped<QimaoAuthorService>();
builder.Services.AddScoped<IQimaoCredentialProtector, QimaoCredentialProtector>();
builder.Services.AddScoped<IQimaoPublishService, QimaoPublishService>();
builder.Services.AddScoped<IQimaoPathProbeService, QimaoPathProbeService>();
builder.Services.AddHostedService<QimaoPublishWorker>();

builder.Services.AddScoped<IRefreshTokenStore, SqlSugarRefreshTokenStore>();
builder.Services.AddScoped<IEmailVerificationStore, SqlSugarEmailVerificationStore>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SmtpOptions.SectionName));
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IGuestAccessService, GuestAccessService>();
builder.Services.AddScoped<ILoginSessionService, LoginSessionService>();
builder.Services.AddScoped<IIpLocationService, IpLocationService>();
builder.Services.AddScoped<IOperationLogService, OperationLogService>();
builder.Services.AddScoped<OperationLogActionFilter>();
builder.Services.AddScoped<IOllamaClient, OllamaClient>();
builder.Services.AddScoped<IEmbeddingClient>(sp => sp.GetRequiredService<IOllamaClient>());
builder.Services.AddScoped<IQdrantClient, QdrantClient>();
builder.Services.AddHostedService<QdrantCollectionInitializer>();
builder.Services.AddScoped<ITranslationService, TranslationService>();
builder.Services.AddScoped<INovelTextPreprocessor, NovelTextPreprocessor>();
builder.Services.AddSingleton<INovelSensitiveWordChecker, NovelSensitiveWordChecker>();
builder.Services.AddScoped<INovelOllamaService, NovelOllamaService>();
builder.Services.AddScoped<INovelJobService, NovelJobService>();
builder.Services.AddSingleton<NovelJobRegistry>();
builder.Services.AddScoped<IRbacService, RbacService>();
builder.Services.AddScoped<INovelWritingSettingsService, NovelWritingSettingsService>();
builder.Services.AddScoped<INovelService, NovelService>();
builder.Services.AddScoped<IShortStorySkillService, ShortStorySkillService>();
builder.Services.AddScoped<IMusicSkillService, MusicSkillService>();
builder.Services.AddScoped<IShortStoryBatchService, ShortStoryBatchService>();
builder.Services.AddHostedService<ShortStoryBatchWorker>();
builder.Services.AddScoped<IPublishPlatformService, PublishPlatformService>();
builder.Services.AddScoped<IShortStoryPublishPlatform, WeChatMpPublishPlatform>();
builder.Services.AddHttpClient<WeChatMpClient>();
builder.Services.AddMemoryCache();
builder.Services.AddHostedService<PublishPlatformWorker>();

builder.Services.AddScoped<IAssistantService, AssistantService>();

builder.Services.AddScoped<IMusicService, MusicService>();
builder.Services.AddScoped<IMusicLyricsService, MusicLyricsService>();
builder.Services.AddSingleton<IWhisperTranscriptionClient, WhisperTranscriptionClient>();
builder.Services.AddSingleton<ISunoLyricsTimelineClient, SunoLyricsTimelineClient>();
builder.Services.AddScoped<IMusicLrcAlignService, MusicLrcAlignService>();
builder.Services.AddScoped<IMusicLrcService, MusicLrcService>();
builder.Services.AddSingleton<MusicJobRegistry>();
builder.Services.AddScoped<IMusicProgressNotifier, MusicHubProgressNotifier>();
builder.Services.AddScoped<MusicProviderRouter>();
builder.Services.AddSingleton<IMusicProvider, SunoMusicProvider>();
builder.Services.AddSingleton<IMusicProvider, ReplicateMusicProvider>();
builder.Services.AddSingleton<IMusicProvider, DemoMusicProvider>();
builder.Services.AddSingleton<MusicGenSidecarProvider>();
builder.Services.AddSingleton<IMusicProvider>(sp => sp.GetRequiredService<MusicGenSidecarProvider>());
builder.Services.AddHttpClient(nameof(SunoMusicProvider), (sp, client) =>
{
    var opts = sp.GetRequiredService<IOptions<MusicOptions>>().Value;
    client.Timeout = TimeSpan.FromSeconds(opts.SunoSubmitTimeoutSeconds);
});
builder.Services.AddHttpClient(SunoMusicProvider.DownloadHttpClientName, (sp, client) =>
{
    var opts = sp.GetRequiredService<IOptions<MusicOptions>>().Value;
    client.Timeout = TimeSpan.FromSeconds(opts.SunoDownloadTimeoutSeconds);
});
builder.Services.AddHttpClient(nameof(ReplicateMusicProvider));
builder.Services.AddHttpClient(nameof(MusicGenSidecarProvider));
builder.Services.AddHostedService<MusicGenerationWorker>();

builder.Services.AddScoped<IDramaSkillService, DramaSkillService>();
builder.Services.AddScoped<IDramaScriptService, DramaScriptService>();
builder.Services.AddScoped<IDramaComposeService, DramaComposeService>();
builder.Services.AddScoped<IDramaTtsService, DramaTtsService>();
builder.Services.AddScoped<IDramaBgmService, DramaBgmService>();
builder.Services.AddScoped<IDramaSfxService, DramaSfxService>();
builder.Services.AddScoped<IDramaAssetExportService, DramaAssetExportService>();
builder.Services.AddScoped<IDramaService, DramaService>();
builder.Services.AddSingleton<DramaJobRegistry>();
builder.Services.AddScoped<IDramaProgressNotifier, DramaHubProgressNotifier>();
builder.Services.AddScoped<DramaProviderRouter>();
builder.Services.AddSingleton<IDramaVideoProvider, DemoDramaProvider>();
builder.Services.AddSingleton<IDramaVideoProvider, ReplicateDramaProvider>();
builder.Services.AddSingleton<IDramaVideoProvider, DramaSidecarProvider>();
builder.Services.AddSingleton<IDramaVideoProvider, JimengDramaProvider>();
builder.Services.AddSingleton<IDramaVideoProvider, HyunApiDramaProvider>();
builder.Services.AddHttpClient(nameof(JimengDramaProvider), client =>
{
    client.Timeout = TimeSpan.FromMinutes(10);
});
builder.Services.AddHttpClient(nameof(HyunApiDramaProvider), client =>
{
    client.Timeout = TimeSpan.FromMinutes(15);
});
builder.Services.AddHttpClient(nameof(DramaSidecarProvider));
builder.Services.AddHttpClient(nameof(DramaTtsService), client =>
{
    client.Timeout = TimeSpan.FromMinutes(5);
});
builder.Services.AddHostedService<DramaGenerationWorker>();

builder.Services.AddKnowledgeBusiness();
builder.Services.AddAuthBusiness();
builder.Services.AddScoped<IKnowledgeProgressNotifier, KnowledgeHubProgressNotifier>();
builder.Services.AddSingleton<IFfmpegPathProvider, KnowledgeFfmpegPathProvider>();

builder.Services.AddScoped<IExternalAgentService, ExternalAgentService>();
builder.Services.AddScoped<IPrototypeStore, SqlSugarPrototypeStore>();
builder.Services.AddScoped<IPrototypeService, PrototypeService>();
builder.Services.AddScoped<IPrototypeProgressNotifier, PrototypeHubProgressNotifier>();
builder.Services.AddScoped<IPrototypeSkillService, PrototypeSkillService>();

// ─── 远程模型热插拔系统 ────────────────────────────────
builder.Services.AddSingleton<IHubUserContext, HubUserContext>();
builder.Services.AddScoped<ICurrentUserAccessor, CurrentUserAccessor>();
builder.Services.AddSingleton<OllamaLLMClient>();
builder.Services.AddSingleton<ILLMClient>(sp => sp.GetRequiredService<OllamaLLMClient>());
builder.Services.AddSingleton<ModelRouter>();
builder.Services.AddSingleton<IModelRouter>(sp => sp.GetRequiredService<ModelRouter>());


var jwtOptions = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = signingKey,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && (
                    path.StartsWithSegments("/hubs/translation") ||
                    path.StartsWithSegments("/hubs/novel") ||
                    path.StartsWithSegments("/hubs/assistant") ||
                    path.StartsWithSegments("/hubs/music") ||
                    path.StartsWithSegments("/hubs/drama") ||
                    path.StartsWithSegments("/hubs/knowledge")))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            },
            OnTokenValidated = async context =>
            {
                var sid = context.Principal?.FindFirst("sid")?.Value;
                if (string.IsNullOrWhiteSpace(sid) || !Guid.TryParse(sid, out var sessionId))
                {
                    return;
                }

                var loginSessions = context.HttpContext.RequestServices.GetRequiredService<ILoginSessionService>();
                if (!await loginSessions.IsSessionActiveAsync(sessionId, context.HttpContext.RequestAborted))
                {
                    context.Fail("登录会话已失效，请重新登录。");
                    return;
                }

                await loginSessions.TouchSessionAsync(sessionId, context.HttpContext.RequestAborted);
            }
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddPermissionAuthorization();

builder.Services.AddCors(options =>
{
    options.AddPolicy("DesktopClient", policy =>
    {
        var configured = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? Array.Empty<string>();
        var allowCpolar = builder.Configuration.GetValue("Cors:AllowCpolarTunnel", true);
        var defaults = new[]
        {
            "http://localhost:5173",
            "http://127.0.0.1:5173",
            "http://localhost:4173",
            "http://127.0.0.1:4173"
        };
        var allowList = defaults
            .Concat(configured)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim().TrimEnd('/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        policy
            .SetIsOriginAllowed(origin =>
            {
                if (string.IsNullOrWhiteSpace(origin)) return false;
                if (allowList.Any(a => string.Equals(a, origin, StringComparison.OrdinalIgnoreCase)))
                    return true;
                if (!allowCpolar) return false;
                if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)) return false;
                // cpolar 公网域名（免费/付费常见后缀）
                var host = uri.Host;
                return host.EndsWith(".cpolar.cn", StringComparison.OrdinalIgnoreCase)
                       || host.EndsWith(".cpolar.top", StringComparison.OrdinalIgnoreCase)
                       || host.EndsWith(".cpolar.io", StringComparison.OrdinalIgnoreCase)
                       || host.EndsWith(".cpolar.com", StringComparison.OrdinalIgnoreCase);
            })
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("DesktopClient");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<TranslationHub>("/hubs/translation");
app.MapHub<NovelHub>("/hubs/novel");
app.MapHub<AssistantHub>("/hubs/assistant");
app.MapHub<MusicHub>("/hubs/music");
app.MapHub<DramaHub>("/hubs/drama");
app.MapHub<PrototypeHub>("/hubs/prototype");
app.MapHub<KnowledgeHub>("/hubs/knowledge");
app.MapGet("/api/health", () => Results.Ok(new { status = "online", service = "CyberTranslator.Api" }));

app.Run();
