using CyberTranslator.Api.Hubs;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Drama;

public sealed class DramaGenerationWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly DramaOptions _options;
    private readonly ILogger<DramaGenerationWorker> _logger;

    public DramaGenerationWorker(
        IServiceProvider serviceProvider,
        IOptions<DramaOptions> options,
        ILogger<DramaGenerationWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IDramaService>();
                await service.ProcessPendingJobsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Drama generation worker iteration failed");
            }

            await Task.Delay(TimeSpan.FromSeconds(_options.PollIntervalSeconds), stoppingToken);
        }
    }
}

public interface IDramaProgressNotifier
{
    Task NotifyJobStartedAsync(Guid userId, DramaGenerationJobSummary job, CancellationToken ct);
    Task NotifyJobProgressAsync(Guid userId, DramaJobProgressEvent progress, CancellationToken ct);
    Task NotifyJobCompletedAsync(Guid userId, Guid jobId, Guid episodeId, string? videoUrl, CancellationToken ct);
    Task NotifyJobFailedAsync(Guid userId, Guid jobId, string message, CancellationToken ct);
}

public sealed class DramaHubProgressNotifier : IDramaProgressNotifier
{
    private readonly IHubContext<DramaHub> _hub;

    public DramaHubProgressNotifier(IHubContext<DramaHub> hub) => _hub = hub;

    public Task NotifyJobStartedAsync(Guid userId, DramaGenerationJobSummary job, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("JobStarted", job, ct);

    public Task NotifyJobProgressAsync(Guid userId, DramaJobProgressEvent progress, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("JobProgress", progress, ct);

    public Task NotifyJobCompletedAsync(Guid userId, Guid jobId, Guid episodeId, string? videoUrl, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("JobCompleted", new { jobId, episodeId, videoUrl }, ct);

    public Task NotifyJobFailedAsync(Guid userId, Guid jobId, string message, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("JobFailed", new { jobId, message }, ct);
}
