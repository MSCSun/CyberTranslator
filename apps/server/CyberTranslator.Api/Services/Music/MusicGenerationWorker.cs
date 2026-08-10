using CyberTranslator.Api.Hubs;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Options;
using CyberTranslator.Business.Knowledge.Options;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace CyberTranslator.Api.Services.Music;

public sealed class MusicGenerationWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly MusicOptions _options;
    private readonly ILogger<MusicGenerationWorker> _logger;

    public MusicGenerationWorker(
        IServiceProvider serviceProvider,
        IOptions<MusicOptions> options,
        ILogger<MusicGenerationWorker> logger)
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
                var service = scope.ServiceProvider.GetRequiredService<IMusicService>();
                await service.ProcessPendingJobsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Music generation worker iteration failed");
            }

            await Task.Delay(TimeSpan.FromSeconds(_options.PollIntervalSeconds), stoppingToken);
        }
    }
}

public interface IMusicProgressNotifier
{
    Task NotifyJobStartedAsync(Guid userId, MusicGenerationJobSummary job, CancellationToken ct);
    Task NotifyJobProgressAsync(Guid userId, Guid jobId, double progress, string? step, CancellationToken ct);
    Task NotifyJobCompletedAsync(Guid userId, Guid jobId, Guid trackId, string? audioUrl, CancellationToken ct);
    Task NotifyJobFailedAsync(Guid userId, Guid jobId, string message, CancellationToken ct);
}

public sealed class MusicHubProgressNotifier : IMusicProgressNotifier
{
    private readonly IHubContext<MusicHub> _hub;

    public MusicHubProgressNotifier(IHubContext<MusicHub> hub)
    {
        _hub = hub;
    }

    public Task NotifyJobStartedAsync(Guid userId, MusicGenerationJobSummary job, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("JobStarted", job, ct);

    public Task NotifyJobProgressAsync(Guid userId, Guid jobId, double progress, string? step, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("JobProgress", new { jobId, progress, step }, ct);

    public Task NotifyJobCompletedAsync(Guid userId, Guid jobId, Guid trackId, string? audioUrl, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("JobCompleted", new { jobId, trackId, audioUrl }, ct);

    public Task NotifyJobFailedAsync(Guid userId, Guid jobId, string message, CancellationToken ct) =>
        _hub.Clients.User(userId.ToString()).SendAsync("JobFailed", new { jobId, message }, ct);
}
