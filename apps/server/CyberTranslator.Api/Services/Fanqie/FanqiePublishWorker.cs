using Microsoft.Data.SqlClient;

namespace CyberTranslator.Api.Services.Fanqie;

public sealed class FanqiePublishWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<FanqiePublishWorker> _logger;

    public FanqiePublishWorker(IServiceProvider serviceProvider, ILogger<FanqiePublishWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // 等待 DatabaseInitializer 完成建表
        await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IFanqiePublishService>();
                await service.ProcessDueTasksAsync(stoppingToken);
            }
            catch (SqlException ex) when (ex.Number == 208)
            {
                _logger.LogWarning("Fanqie 数据表尚未就绪，等待 DatabaseInitializer 建表后重试。");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Fanqie publish worker iteration failed");
            }

            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }
}
