namespace VoltechStore.Application.DTOs.Orders;

public sealed record AdminOrderRow(int Id, string OrderCode, string OrderStatus, string PaymentStatus,
    string PaymentMethod, decimal TotalAmount, DateTime CreatedAt, string ReceiverName, int? ShipperId);
public sealed record AdminOrderPage(IReadOnlyList<AdminOrderRow> Items, int Page, bool HasMore);
public sealed record DeliveryProofInfo(int Id, DateTime UploadedAt);
public sealed record AdminOrderDetail(OrderDto Order, string ReceiverName, string ReceiverPhone,
    string ShippingAddress, string? OrderNote, int? ShipperId, string? ShipperName,
    DateTime? DeliveredAt, IReadOnlyList<DeliveryProofInfo> Proofs);
public sealed record ShipperOption(int Id, string FullName);
public sealed record DailyRevenue(DateTime Date, decimal Total);
public sealed record AdminDashboard(decimal Revenue, int Orders, int Pending, int ActiveProducts,
    IReadOnlyList<DailyRevenue> DailyRevenue, IReadOnlyList<AdminOrderRow> RecentOrders);
