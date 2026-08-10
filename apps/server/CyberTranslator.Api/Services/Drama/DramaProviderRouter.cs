using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Api.Services.Drama.Providers;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Drama;

public sealed class ResolvedDramaProvider
{
    public required IDramaVideoProvider Provider { get; init; }
    public string? ApiKey { get; init; }
    public string? ApiSecret { get; init; }
    public string? ApiBaseUrl { get; init; }
    public string? ModelName { get; init; }
    public string ProviderLabel { get; init; } = string.Empty;
    public string Purpose { get; init; } = DramaProviderPurpose.Image;
}

public sealed class DramaProviderRouter
{
    private readonly IEnumerable<IDramaVideoProvider> _providers;
    private readonly IDramaStore _store;
    private readonly DramaOptions _options;

    public DramaProviderRouter(
        IEnumerable<IDramaVideoProvider> providers,
        IDramaStore store,
        IOptions<DramaOptions> options)
    {
        _providers = providers;
        _store = store;
        _options = options.Value;
    }

    public Task<ResolvedDramaProvider> ResolveAsync(Guid userId, string? preferredProvider, CancellationToken ct) =>
        ResolveAsync(userId, preferredProvider, DramaProviderPurpose.Image, ct);

    public async Task<ResolvedDramaProvider> ResolveAsync(
        Guid userId,
        string? preferredProvider,
        string? purpose,
        CancellationToken ct)
    {
        var normalizedPurpose = DramaProviderPurpose.Normalize(purpose);

        if (!string.IsNullOrWhiteSpace(preferredProvider))
        {
            var named = await TryResolveNamedAsync(userId, preferredProvider.Trim(), normalizedPurpose, ct);
            if (named is not null) return named;
        }

        var userProvider = await _store.GetActiveProviderAsync(userId, null, normalizedPurpose);
        if (userProvider is not null)
        {
            var mapped = MapUserProvider(userProvider);
            if (mapped is not null) return mapped;
        }

        // 视频用途：若未配置 Video Provider，不要静默落到出图模型
        if (normalizedPurpose == DramaProviderPurpose.Video && !_options.EnableDemoProvider)
        {
            throw new InvalidOperationException(
                "未配置用途为 Video 的漫剧 Provider。请在「漫剧 Provider」中新增视频生成模型（HyunAPI / 即梦 Seedance）。");
        }

        return ResolveDefault(normalizedPurpose);
    }

    private ResolvedDramaProvider ResolveDefault(string purpose)
    {
        var name = _options.DefaultProvider?.Trim() ?? "Demo";
        if (name.Equals("Jimeng", StringComparison.OrdinalIgnoreCase))
        {
            return ResolveBuiltIn("Jimeng", null, null, _options.JimengApiBaseUrl, ResolveJimengModel(purpose), purpose);
        }

        if (name.Equals("HyunAPI", StringComparison.OrdinalIgnoreCase))
        {
            var model = purpose == DramaProviderPurpose.Video
                ? _options.HyunApiVideoModel
                : _options.HyunApiImageModel;
            return ResolveBuiltIn("HyunAPI", null, null, _options.HyunApiBaseUrl, model, purpose);
        }

        if (name.Equals("Replicate", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(_options.ReplicateApiKey))
        {
            var model = purpose == DramaProviderPurpose.Video
                ? _options.ReplicateVideoModel
                : _options.ReplicateImageModel;
            return ResolveBuiltIn("Replicate", _options.ReplicateApiKey, null, null, model, purpose);
        }

        if (_options.EnableDemoProvider)
        {
            return ResolveBuiltIn("Demo", null, null, null, null, purpose);
        }

        throw new InvalidOperationException(
            purpose == DramaProviderPurpose.Video
                ? "未配置用途为 Video 的漫剧 Provider。请在「漫剧 Provider」中新增视频模型（Jimeng / HyunAPI），或启用 Demo。"
                : "未配置可用的漫剧 Provider。请启用 Demo 或配置即梦/HyunAPI/Replicate。");
    }

    private async Task<ResolvedDramaProvider?> TryResolveNamedAsync(
        Guid userId, string name, string purpose, CancellationToken ct)
    {
        var userProvider = await _store.GetActiveProviderAsync(userId, name, purpose);
        if (userProvider is not null)
        {
            return MapUserProvider(userProvider);
        }

        if (name.Equals("Demo", StringComparison.OrdinalIgnoreCase) && _options.EnableDemoProvider)
        {
            return ResolveBuiltIn("Demo", null, null, null, null, purpose);
        }

        if (name.Equals("Jimeng", StringComparison.OrdinalIgnoreCase))
        {
            return ResolveBuiltIn("Jimeng", null, null, _options.JimengApiBaseUrl, ResolveJimengModel(purpose), purpose);
        }

        if (name.Equals("HyunAPI", StringComparison.OrdinalIgnoreCase)
            || name.Equals("HyunApi", StringComparison.OrdinalIgnoreCase)
            || name.Equals("汇云", StringComparison.OrdinalIgnoreCase))
        {
            var model = purpose == DramaProviderPurpose.Video
                ? _options.HyunApiVideoModel
                : _options.HyunApiImageModel;
            return ResolveBuiltIn("HyunAPI", null, null, _options.HyunApiBaseUrl, model, purpose);
        }

        if (name.Equals("Replicate", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(_options.ReplicateApiKey))
        {
            var model = purpose == DramaProviderPurpose.Video
                ? _options.ReplicateVideoModel
                : _options.ReplicateImageModel;
            return ResolveBuiltIn("Replicate", _options.ReplicateApiKey, null, null, model, purpose);
        }

        if (name.Equals("Sidecar", StringComparison.OrdinalIgnoreCase))
        {
            return ResolveBuiltIn("Sidecar", null, null, _options.DramaSidecarUrl, null, purpose);
        }

        return null;
    }

    private string ResolveJimengModel(string purpose) =>
        purpose == DramaProviderPurpose.Video
            ? _options.JimengVideoModel
            : _options.JimengImageModel;

    private ResolvedDramaProvider? MapUserProvider(DramaProviderEntity entity)
    {
        var provider = _providers.FirstOrDefault(p =>
            p.ProviderName.Equals(entity.ProviderName, StringComparison.OrdinalIgnoreCase));
        if (provider is null) return null;

        return new ResolvedDramaProvider
        {
            Provider = provider,
            ApiKey = entity.ApiKey,
            ApiSecret = entity.ApiSecret,
            ApiBaseUrl = entity.ApiBaseUrl,
            ModelName = entity.ModelName,
            ProviderLabel = entity.ProviderName,
            Purpose = DramaProviderPurpose.Normalize(entity.Purpose)
        };
    }

    private ResolvedDramaProvider ResolveBuiltIn(
        string name,
        string? apiKey,
        string? apiSecret,
        string? apiBaseUrl,
        string? modelName,
        string purpose)
    {
        var provider = _providers.FirstOrDefault(p =>
            p.ProviderName.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"未注册漫剧 Provider：{name}");

        return new ResolvedDramaProvider
        {
            Provider = provider,
            ApiKey = apiKey,
            ApiSecret = apiSecret,
            ApiBaseUrl = apiBaseUrl,
            ModelName = modelName,
            ProviderLabel = name,
            Purpose = purpose
        };
    }
}
