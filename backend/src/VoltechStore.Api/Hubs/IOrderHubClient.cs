namespace VoltechStore.Api.Hubs;

public interface IOrderHubClient
{
    Task ReceiveNewOrder(NewOrderNotice notice);
    Task OrderAssigned(OrderStatusNotice notice);
    Task OrderDelivered(OrderStatusNotice notice);
}

public sealed record NewOrderNotice(
    int OrderId, string OrderCode, string OrderStatus, string PaymentStatus,
    string PaymentMethod, decimal TotalAmount, DateTime OccurredAt);

public sealed record OrderStatusNotice(
    int OrderId, string OrderCode, string OrderStatus, string PaymentStatus, DateTime OccurredAt);
