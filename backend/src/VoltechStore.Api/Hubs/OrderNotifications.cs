using System.Globalization;
using Microsoft.AspNetCore.SignalR;
using VoltechStore.Application.DTOs.Orders;

namespace VoltechStore.Api.Hubs;

public sealed class OrderNotifications(
    IHubContext<OrderHub, IOrderHubClient> hub,
    ILogger<OrderNotifications> logger)
{
    public Task NewOrderAsync(OrderDto order)
        => PublishAsync(order.Id, nameof(IOrderHubClient.ReceiveNewOrder), () =>
            hub.Clients.Group(OrderHub.AdminGroup).ReceiveNewOrder(new NewOrderNotice(
                order.Id, order.OrderCode, order.OrderStatus, order.PaymentStatus,
                order.PaymentMethod, order.TotalAmount, DateTime.UtcNow)));

    public Task AssignedAsync(ShipmentDto shipment, int shipperId)
        => PublishAsync(shipment.Id, nameof(IOrderHubClient.OrderAssigned), () =>
            hub.Clients.User(UserKey(shipperId)).OrderAssigned(ToNotice(shipment)));

    public Task DeliveredAsync(ShipmentDto shipment, int customerId)
        => PublishAsync(shipment.Id, nameof(IOrderHubClient.OrderDelivered), () =>
            hub.Clients.User(UserKey(customerId)).OrderDelivered(ToNotice(shipment)));

    // Gọi sau khi transaction commit. Lỗi gửi thông báo không làm API báo lỗi lưu đơn.
    private async Task PublishAsync(int orderId, string eventName, Func<Task> send)
    {
        try
        {
            await send();
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "Order notification {EventName} failed for order {OrderId}", eventName, orderId);
        }
    }

    private static string UserKey(int id) => id.ToString(CultureInfo.InvariantCulture);

    private static OrderStatusNotice ToNotice(ShipmentDto shipment)
        => new(shipment.Id, shipment.OrderCode, shipment.OrderStatus, shipment.PaymentStatus, DateTime.UtcNow);
}
