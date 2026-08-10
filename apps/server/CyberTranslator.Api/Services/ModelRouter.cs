using System.Collections.Concurrent;
using CyberTranslator.Core.Llm;
using CyberTranslator.Infrastructure.Abstractions;
using CyberTranslator.Infrastructure.Entities;
using CyberTranslator.Api.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services;

/// <summary>
/// 热插拔模型路由器（单例）。
/// 根据用户配置的远程供应商与用途，在 Ollama（本地）和 OpenAI 兼容 API（远程）之间切换。
/// </summary>
public sealed class ModelRouter : IModelRouter, IDisposable
{
    private readonly OllamaLLMClient _ollamaClient;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ModelRouter> _logger;
    private readonly string _ollamaDefaultModel;
    private readonly string _ollamaVisionModel;
    private readonly string _novelDefaultModel;

    private readonly ConcurrentDictionary<Guid, CachedClient> _clientCache = new();

    public ModelRouter(
        OllamaLLMClient ollamaClient,
        IServiceScopeFactory scopeFactory,
        IOptions<OllamaOptions> ollamaOptions,
        IOptions<NovelOptions> novelOptions,
        ILogger<ModelRouter> logger)
    {
        _ollamaClient = ollamaClient;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _ollamaDefaultModel = ollamaOptions.Value.DefaultModel;
        _ollamaVisionModel = ollamaOptions.Value.VisionModel?.Trim() ?? "";
        _novelDefaultModel = novelOptions.Value.DefaultModel;
    }

    public async Task<ILLMClient> ResolveAsync(Guid userId, string purpose, CancellationToken ct)
    {
        var resolved = await ResolveWithInfoAsync(userId, purpose, ct);
        return resolved.Client;
    }

    public async Task<ResolvedModel> ResolveWithInfoAsync(Guid userId, string purpose, CancellationToken ct)
    {
        var normalizedPurpose = ModelPurpose.Normalize(purpose);
        ModelProviderEntity? provider;
        await using (var scope = _scopeFactory.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IModelProviderStore>();
            provider = await store.GetActiveAsync(userId, normalizedPurpose, ct);

            // 漫剧子用途未配置时回退到 Drama
            if (provider is null
                && ModelPurpose.IsDramaPurpose(normalizedPurpose)
                && !normalizedPurpose.Equals(ModelPurpose.Drama, StringComparison.OrdinalIgnoreCase))
            {
                provider = await store.GetActiveAsync(userId, ModelPurpose.Drama, ct);
                if (provider is not null)
                {
                    _logger.LogDebug(
                        "User {UserId}: purpose {Purpose} falls back to Drama provider",
                        userId, normalizedPurpose);
                }
            }
        }

        if (provider is null)
        {
            _logger.LogDebug(
                "User {UserId}: no active provider for {Purpose}, using Ollama fallback",
                userId, normalizedPurpose);
            var fallbackModel = ResolveOllamaFallbackModel(normalizedPurpose);
            return Wrap(userId, Guid.Empty, normalizedPurpose, fallbackModel, "Ollama", false, _ollamaClient);
        }

        var client = TryGetRemoteClient(provider);
        if (client is null)
        {
            _logger.LogWarning(
                "User {UserId}: remote provider {ProviderName} unavailable, using Ollama fallback",
                userId, provider.ProviderName);
            var fallbackModel = ResolveOllamaFallbackModel(normalizedPurpose);
            return Wrap(userId, Guid.Empty, normalizedPurpose, fallbackModel, "Ollama", false, _ollamaClient);
        }

        _logger.LogInformation(
            "User {UserId}: purpose {Purpose} → {ProviderName} / {ModelName}",
            userId, normalizedPurpose, provider.ProviderName, provider.ModelName);

        return Wrap(
            userId,
            provider.Id,
            normalizedPurpose,
            provider.ModelName,
            provider.ProviderName,
            true,
            client);
    }

    private string ResolveOllamaFallbackModel(string purpose)
    {
        if (purpose.Equals(ModelPurpose.KnowledgeVision, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(_ollamaVisionModel))
            {
                throw new InvalidOperationException(
                    "插图描述需要视觉模型：请在「系统 → AI 模型配置」为用途「知识库·插图描述」配置 GPT-4o / Qwen-VL 等，" +
                    "或在 Ollama:VisionModel / Knowledge:LocalOcr:Model 填写本地多模态模型（如 qwen2.5vl:latest）。" +
                    "当前 DefaultModel（如 deepseek-r1）为纯文本，不支持图片。");
            }

            return _ollamaVisionModel;
        }

        return purpose switch
        {
            ModelPurpose.Translation or ModelPurpose.Assistant or ModelPurpose.Music or ModelPurpose.Knowledge
                => _ollamaDefaultModel,
            _ => _novelDefaultModel
        };
    }

    private ResolvedModel Wrap(
        Guid userId,
        Guid providerId,
        string purpose,
        string modelName,
        string providerName,
        bool isRemote,
        ILLMClient client)
    {
        var logging = new LoggingLLMClient(
            client,
            _scopeFactory,
            _logger,
            userId,
            providerId,
            purpose,
            modelName);
        return new ResolvedModel(logging, modelName, providerName, isRemote, purpose);
    }

    public void Invalidate(Guid providerId)
    {
        DisposeCached(providerId);
        _logger.LogInformation("Provider {ProviderId} cache invalidated", providerId);
    }

    private ILLMClient? TryGetRemoteClient(ModelProviderEntity provider)
    {
        try
        {
            return GetOrCreateClient(provider);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Remote provider {ProviderId} init failed", provider.Id);
            return null;
        }
    }

    private ILLMClient GetOrCreateClient(ModelProviderEntity provider)
    {
        _clientCache.TryGetValue(provider.Id, out var cached);
        if (cached is not null && cached.ProviderUpdatedAt == provider.UpdatedAt)
            return cached.Client;

        if (cached is not null)
            DisposeCached(provider.Id);

        var remoteClient = CreateRemoteClient(provider);
        var adapter = new RemoteLLMAdapter(remoteClient);
        _clientCache[provider.Id] = new CachedClient(
            adapter, remoteClient, provider.UpdatedAt, DateTime.UtcNow);
        return adapter;
    }

    private static OpenAIChatClient CreateRemoteClient(ModelProviderEntity provider)
    {
        if (string.IsNullOrWhiteSpace(provider.ApiBaseUrl))
            throw new InvalidOperationException($"供应商 {provider.ProviderName} 未配置 ApiBaseUrl");
        if (string.IsNullOrWhiteSpace(provider.ApiKey))
            throw new InvalidOperationException($"供应商 {provider.ProviderName} 未配置 ApiKey");

        return new OpenAIChatClient(
            provider.ApiBaseUrl,
            provider.ApiKey,
            provider.ModelName,
            ResolveTimeoutSeconds(provider),
            provider.EnableThinking,
            provider.ReasoningEffort);
    }

    private static int ResolveTimeoutSeconds(ModelProviderEntity provider)
    {
        var configured = provider.TimeoutSeconds > 0 ? provider.TimeoutSeconds : 120;
        var minimum = ModelPurpose.MinimumTimeoutSeconds(provider.Purpose, provider.EnableThinking);
        return Math.Max(configured, minimum);
    }

    private void DisposeCached(Guid providerId)
    {
        if (_clientCache.TryRemove(providerId, out var cached))
        {
            cached.RemoteClient?.Dispose();
        }
    }

    public void Dispose()
    {
        foreach (var kv in _clientCache)
            kv.Value.RemoteClient?.Dispose();
        _clientCache.Clear();
    }

    private sealed class RemoteLLMAdapter : ILLMClient
    {
        private readonly OpenAIChatClient _inner;

        public RemoteLLMAdapter(OpenAIChatClient inner) => _inner = inner;

        public Task<string> SendAsync(
            string prompt,
            bool jsonMode,
            CancellationToken ct,
            string? model = null,
            double? temperature = null,
            int? maxTokens = null)
            => _inner.SendAsync(prompt, jsonMode, ct, temperature, maxTokens);

        public IAsyncEnumerable<string> StreamAsync(
            string prompt,
            CancellationToken ct,
            string? model = null,
            bool jsonMode = false,
            double? temperature = null,
            int? maxTokens = null)
            => _inner.StreamAsync(prompt, ct, jsonMode, temperature, maxTokens);

        public Task<string> SendWithImagesAsync(
            string prompt,
            IReadOnlyList<VisionImageInput> images,
            CancellationToken ct,
            string? model = null,
            double? temperature = null,
            int? maxTokens = null)
            => _inner.SendWithImagesAsync(prompt, images, ct, temperature, maxTokens);
    }

    private sealed class CachedClient(
        ILLMClient client,
        OpenAIChatClient remoteClient,
        DateTime? providerUpdatedAt,
        DateTime createdAt)
    {
        public ILLMClient Client { get; } = client;
        public OpenAIChatClient RemoteClient { get; } = remoteClient;
        public DateTime? ProviderUpdatedAt { get; } = providerUpdatedAt;
        public DateTime CreatedAt { get; } = createdAt;
    }
}
