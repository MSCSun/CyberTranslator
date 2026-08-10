using CyberTranslator.Business.Knowledge.Options;
using CyberTranslator.Business.Knowledge.Abstractions;
using CyberTranslator.Business.Knowledge.Models;
namespace CyberTranslator.Business.Knowledge.Services.Workers;

public sealed class KnowledgeIngestWorker : BackgroundService
{
    private readonly IServiceProvider _sp;
    private readonly ILogger<KnowledgeIngestWorker> _logger;
    private int _tick;

    public KnowledgeIngestWorker(
        IServiceProvider sp,
        ILogger<KnowledgeIngestWorker> logger)
    {
        _sp = sp;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(4), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _sp.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IKnowledgeService>();
                await service.ProcessPendingJobsAsync(stoppingToken);
                await service.ProcessPendingGraphExtractJobsAsync(stoppingToken);

                _tick++;
                if (_tick % 30 == 0)
                    await service.ProcessDueCrawlSitesAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Knowledge ingest worker iteration failed");
            }

            await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
        }
    }
}
