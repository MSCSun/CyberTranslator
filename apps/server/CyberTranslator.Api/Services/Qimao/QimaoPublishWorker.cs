using Microsoft.Data.SqlClient;

namespace CyberTranslator.Api.Services.Qimao;

public sealed class QimaoPublishWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<QimaoPublishWorker> _logger;

    public QimaoPublishWorker(IServiceProvider serviceProvider, ILogger<QimaoPublishWorker> logger)
    {
        _serviceProvider = serviceProvider;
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
                var service = scope.ServiceProvider.GetRequiredService<IQimaoPublishService>();
                await service.ProcessDueTasksAsync(stoppingToken);
            }
            catch (SqlException ex) when (ex.Number == 208)
            {
                _logger.LogWarning("Qimao 数据表尚未就绪，等待 DatabaseInitializer 建表后重试。");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Qimao publish worker iteration failed");
            }

            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }
}
