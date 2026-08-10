using CyberTranslator.Core.Options;
using System.Net;
using System.Net.Http.Json;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services;

public sealed class QdrantCollectionInitializer : IHostedService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly QdrantOptions _options;
    private readonly KnowledgeOptions _knowledge;
    private readonly ILogger<QdrantCollectionInitializer> _logger;

    public QdrantCollectionInitializer(
        IHttpClientFactory httpClientFactory,
        IOptions<QdrantOptions> options,
        IOptions<KnowledgeOptions> knowledge,
        ILogger<QdrantCollectionInitializer> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _knowledge = knowledge.Value;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Qdrant is disabled. Similar translation / knowledge search is unavailable.");
            return;
        }

        var httpClient = _httpClientFactory.CreateClient();
        httpClient.BaseAddress = new Uri(_options.BaseUrl);
        // Cold start / Docker Qdrant often needs >3s; keep soft-fail if still unreachable.
        httpClient.Timeout = TimeSpan.FromSeconds(Math.Clamp(_options.InitTimeoutSeconds, 3, 30));

        try
        {
            await EnsureCollectionAsync(httpClient, _options.Collection, cancellationToken);
            var knowledgeCollection = string.IsNullOrWhiteSpace(_knowledge.QdrantCollection)
                ? "knowledge_chunks"
                : _knowledge.QdrantCollection;
            await EnsureCollectionAsync(httpClient, knowledgeCollection, cancellationToken);
        }
        catch (Exception ex) when (IsUnreachable(ex))
        {
            _logger.LogInformation(
                "Qdrant is not reachable at {BaseUrl}. Vector search is unavailable until Qdrant starts. " +
                "Or set Qdrant:Enabled=false in appsettings to silence this.",
                _options.BaseUrl);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                "Qdrant collection initialization skipped or failed: {Message}. BaseUrl={BaseUrl}",
                ex.Message,
                _options.BaseUrl);
        }
    }

    private static bool IsUnreachable(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (current is HttpRequestException { InnerException: System.Net.Sockets.SocketException })
                return true;
            if (current is TaskCanceledException or TimeoutException or OperationCanceledException)
                return true;
            if (current is System.Net.Sockets.SocketException)
                return true;
        }

        return false;
    }

    private async Task EnsureCollectionAsync(HttpClient httpClient, string collection, CancellationToken cancellationToken)
    {
        var existsResponse = await httpClient.GetAsync($"/collections/{collection}", cancellationToken);
        if (existsResponse.IsSuccessStatusCode)
        {
            _logger.LogInformation("Qdrant collection {Collection} is ready.", collection);
            return;
        }

        if (existsResponse.StatusCode != HttpStatusCode.NotFound)
            existsResponse.EnsureSuccessStatusCode();

        var createPayload = new
        {
            vectors = new
            {
                size = _options.VectorSize,
                distance = _options.Distance
            }
        };

        var createResponse = await httpClient.PutAsJsonAsync($"/collections/{collection}", createPayload, cancellationToken);
        createResponse.EnsureSuccessStatusCode();
        _logger.LogInformation("Qdrant collection {Collection} created with vector size {VectorSize}.", collection, _options.VectorSize);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
