using System.ComponentModel.DataAnnotations;

namespace VoltechStore.Application.DTOs.Orders;

public sealed record AssignShipperRequest([Range(1, int.MaxValue)] int ShipperId);

public sealed record ShipmentDto(
    int Id, string OrderCode, string OrderStatus, string PaymentStatus,
    int? ShipperId, DateTime? DeliveredAt, int ProofCount);

public sealed record ShipperOrderRow(
    int Id, string OrderCode, string OrderStatus, string PaymentMethod, string PaymentStatus,
    decimal TotalAmount, string ReceiverName, DateTime CreatedAt);
public sealed record ShipperOrderPage(IReadOnlyList<ShipperOrderRow> Items, int Page, bool HasMore);
public sealed record ShipperOrderDetail(
    OrderDto Order, string ReceiverName, string ReceiverPhone, string ShippingAddress,
    string? OrderNote, DateTime? DeliveredAt, int ProofCount);
