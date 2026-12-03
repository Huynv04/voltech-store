using VoltechStore.Application.Services;

namespace VoltechStore.Api.Workers;

public sealed class OrderExpirationService(IServiceScopeFactory scopes, ILogger<OrderExpirationService> logger)
    : OrderMaintenanceWorker(scopes, logger, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(2), "Expired")
{
    protected override Task<List<int>> FindAsync(OrderService orders, DateTime cutoff, int afterId, int limit, CancellationToken ct)
        => orders.FindExpiredAsync(cutoff, afterId, limit, ct);

    protected override Task<bool> ProcessAsync(OrderService orders, int id, DateTime cutoff, CancellationToken ct)
        => orders.TryExpireAsync(id, cutoff, ct);
}
