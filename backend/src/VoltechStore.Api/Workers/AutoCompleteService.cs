using VoltechStore.Application.Services;

namespace VoltechStore.Api.Workers;

public sealed class AutoCompleteService(IServiceScopeFactory scopes, ILogger<AutoCompleteService> logger)
    : OrderMaintenanceWorker(scopes, logger, TimeSpan.FromHours(1), TimeSpan.FromDays(3), "AutoCompleted3Days")
{
    protected override Task<List<int>> FindAsync(OrderService orders, DateTime cutoff, int afterId, int limit, CancellationToken ct)
        => orders.FindDeliveredBeforeAsync(cutoff, afterId, limit, ct);

    protected override Task<bool> ProcessAsync(OrderService orders, int id, DateTime cutoff, CancellationToken ct)
        => orders.TryAutoCompleteAsync(id, cutoff, ct);
}
