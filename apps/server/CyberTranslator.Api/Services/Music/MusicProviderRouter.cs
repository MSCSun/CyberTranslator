using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Api.Services.Music.Providers;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Music;

public sealed class ResolvedMusicProvider
{
    public required IMusicProvider Provider { get; init; }
    public string? ApiKey { get; init; }
    public string? ApiBaseUrl { get; init; }
    public string? ModelName { get; init; }
    public string ProviderLabel { get; init; } = string.Empty;
    public bool IsRemote { get; init; }
}

public sealed class MusicProviderRouter
{
    private readonly IEnumerable<IMusicProvider> _providers;
    private readonly IMusicStore _store;
    private readonly MusicOptions _options;
    private readonly MusicGenSidecarProvider _sidecar;
    private readonly ILogger<MusicProviderRouter> _logger;

    public MusicProviderRouter(
        IEnumerable<IMusicProvider> providers,
        IMusicStore store,
        IOptions<MusicOptions> options,
        MusicGenSidecarProvider sidecar,
        ILogger<MusicProviderRouter> logger)
    {
        _providers = providers;
        _store = store;
        _options = options.Value;
        _sidecar = sidecar;
        _logger = logger;
    }

    public async Task<ResolvedMusicProvider> ResolveAsync(
        Guid userId,
        string? preferredProvider,
        CancellationToken ct)
    {
        var providerName = preferredProvider?.Trim();
        if (!string.IsNullOrWhiteSpace(providerName))
        {
            var explicitProvider = await TryResolveNamedAsync(userId, providerName, ct);
            if (explicitProvider is not null) return explicitProvider;
        }

        var userProvider = await _store.GetActiveProviderAsync(userId, null);
        if (userProvider is not null)
        {
            var resolved = MapUserProvider(userProvider);
            if (resolved is not null) return resolved;
        }

        return ResolveDefault(ct);
    }

    private ResolvedMusicProvider ResolveDefault(CancellationToken ct)
    {
        var defaultName = _options.DefaultProvider?.Trim() ?? "Suno";

        if (string.Equals(defaultName, "Suno", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(_options.SunoApiKey))
        {
            return ResolveBuiltIn("Suno", _options.SunoApiKey, _options.SunoApiBaseUrl, _options.SunoModel, true);
        }

        if (string.Equals(defaultName, "MusicGenSidecar", StringComparison.OrdinalIgnoreCase)
            && _sidecar.IsHealthyAsync(ct).GetAwaiter().GetResult())
        {
            return ResolveBuiltIn("MusicGenSidecar", null, null, null, false);
        }

        if (string.Equals(defaultName, "Replicate", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(_options.ReplicateApiKey))
        {
            return ResolveBuiltIn("Replicate", _options.ReplicateApiKey, null, null, true);
        }

        if (string.Equals(defaultName, "Demo", StringComparison.OrdinalIgnoreCase) && _options.EnableDemoProvider)
        {
            return ResolveBuiltIn("Demo", null, null, null, false);
        }

        if (!string.IsNullOrWhiteSpace(_options.SunoApiKey))
        {
            return ResolveBuiltIn("Suno", _options.SunoApiKey, _options.SunoApiBaseUrl, _options.SunoModel, true);
        }

        if (!string.IsNullOrWhiteSpace(_options.ReplicateApiKey))
        {
            return ResolveBuiltIn("Replicate", _options.ReplicateApiKey, null, null, true);
        }

        if (_options.EnableDemoProvider)
        {
            return ResolveBuiltIn("Demo", null, null, null, false);
        }

        throw new InvalidOperationException("未配置可用的音乐 Provider。请配置 Suno API Key 或启用 Demo 模式。");
    }

    private async Task<ResolvedMusicProvider?> TryResolveNamedAsync(
        Guid userId,
        string providerName,
        CancellationToken ct)
    {
        var userProvider = await _store.GetActiveProviderAsync(userId, providerName);
        if (userProvider is not null)
        {
            return MapUserProvider(userProvider);
        }

        if (providerName.Equals("Suno", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(_options.SunoApiKey))
        {
            return ResolveBuiltIn("Suno", _options.SunoApiKey, _options.SunoApiBaseUrl, _options.SunoModel, true);
        }

        if (providerName.Equals("Replicate", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(_options.ReplicateApiKey))
        {
            return ResolveBuiltIn("Replicate", _options.ReplicateApiKey, null, null, true);
        }

        if (providerName.Equals("MusicGenSidecar", StringComparison.OrdinalIgnoreCase)
            && await _sidecar.IsHealthyAsync(ct))
        {
            return ResolveBuiltIn("MusicGenSidecar", null, null, null, false);
        }

        if (providerName.Equals("Demo", StringComparison.OrdinalIgnoreCase) && _options.EnableDemoProvider)
        {
            return ResolveBuiltIn("Demo", null, null, null, false);
        }

        return null;
    }

    private ResolvedMusicProvider? MapUserProvider(MusicProviderEntity entity)
    {
        var provider = _providers.FirstOrDefault(p =>
            p.ProviderName.Equals(entity.ProviderName, StringComparison.OrdinalIgnoreCase));
        if (provider is null) return null;

        return new ResolvedMusicProvider
        {
            Provider = provider,
            ApiKey = entity.ApiKey,
            ApiBaseUrl = entity.ApiBaseUrl,
            ModelName = MusicSunoCompliance.NormalizeModel(entity.ModelName, _options.SunoModel),
            ProviderLabel = entity.ProviderName,
            IsRemote = provider.ProviderName is "Replicate" or "Suno"
        };
    }

    private ResolvedMusicProvider ResolveBuiltIn(
        string name,
        string? apiKey,
        string? apiBaseUrl,
        string? modelName,
        bool isRemote)
    {
        var provider = _providers.FirstOrDefault(p =>
            p.ProviderName.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"未注册音乐 Provider：{name}");

        return new ResolvedMusicProvider
        {
            Provider = provider,
            ApiKey = apiKey,
            ApiBaseUrl = apiBaseUrl,
            ModelName = MusicSunoCompliance.NormalizeModel(modelName, _options.SunoModel),
            ProviderLabel = name,
            IsRemote = isRemote
        };
    }
}
