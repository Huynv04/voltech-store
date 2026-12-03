using VoltechStore.Application.Services;

namespace VoltechStore.Api.Workers;

public abstract class OrderMaintenanceWorker(
    IServiceScopeFactory scopes, ILogger logger, TimeSpan interval, TimeSpan cutoffOffset, string reason)
    : BackgroundService
{
    private const int BatchSize = 100;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(interval);
        try
        {
            do
            {
                try
                {
                    await SweepAsync(DateTime.UtcNow - cutoffOffset, stoppingToken);
                }
                catch (Exception error) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(error, "Order worker scan failed. Reason: {Reason}", reason);
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Máy chủ đang tắt.
        }
    }

    private async Task SweepAsync(DateTime cutoff, CancellationToken ct)
    {
        var afterId = 0;
        while (!ct.IsCancellationRequested)
        {
            List<int> ids;
            await using (var scope = scopes.CreateAsyncScope())
            {
                var orders = scope.ServiceProvider.GetRequiredService<OrderService>();
                ids = await FindAsync(orders, cutoff, afterId, BatchSize, ct);
            }

            foreach (var id in ids)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var orders = scope.ServiceProvider.GetRequiredService<OrderService>();
                    if (await ProcessAsync(orders, id, cutoff, ct))
                        logger.LogInformation("Order {OrderId} updated by worker. Reason: {Reason}", id, reason);
                }
                catch (Exception error) when (!ct.IsCancellationRequested)
                {
                    logger.LogError(error, "Order {OrderId} could not be updated. Reason: {Reason}", id, reason);
                }
            }

            if (ids.Count < BatchSize)
                return;

            afterId = ids[^1];
        }
    }

    protected abstract Task<List<int>> FindAsync(OrderService orders, DateTime cutoff, int afterId, int limit, CancellationToken ct);
    protected abstract Task<bool> ProcessAsync(OrderService orders, int id, DateTime cutoff, CancellationToken ct);
}
