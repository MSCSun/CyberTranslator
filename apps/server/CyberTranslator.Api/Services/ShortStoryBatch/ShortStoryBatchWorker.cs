using CyberTranslator.Api.Services.ShortStoryBatch;

namespace CyberTranslator.Api.Services.ShortStoryBatch;

public sealed class ShortStoryBatchWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ShortStoryBatchWorker> _logger;

    public ShortStoryBatchWorker(IServiceProvider serviceProvider, ILogger<ShortStoryBatchWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IShortStoryBatchService>();
                await service.ProcessDueItemsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Short story batch worker iteration failed");
            }

            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
    }
}
