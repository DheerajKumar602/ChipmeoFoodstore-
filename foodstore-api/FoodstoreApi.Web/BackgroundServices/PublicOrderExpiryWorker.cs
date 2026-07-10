using FoodstoreApi.Usecase.Interfaces;

namespace FoodstoreApi.Web.BackgroundServices;

public sealed class PublicOrderExpiryWorker(IServiceScopeFactory scopeFactory, ILogger<PublicOrderExpiryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var count = await scope.ServiceProvider.GetRequiredService<IOrderRepository>()
                    .CancelExpiredPublicOrdersAsync(DateTime.UtcNow, stoppingToken);
                if (count > 0) logger.LogInformation("Cancelled {Count} expired public orders", count);
                await timer.WaitForNextTickAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) { logger.LogError(exception, "Public order expiry cycle failed"); }
        }
    }
}
