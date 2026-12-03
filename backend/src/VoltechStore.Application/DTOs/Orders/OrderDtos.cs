namespace VoltechStore.Application.DTOs.Orders;

public sealed record CreateOrderRequest(
    string ReceiverName,
    string ReceiverPhone,
    string ShippingAddress,
    string PaymentMethod,
    string? OrderNote = null);

public sealed record OrderLineDto(int ProductId, string ProductNameSnapshot, decimal UnitPriceAtPurchase, int Quantity);

public sealed record OrderDto(
    int Id,
    string OrderCode,
    string OrderStatus,
    string PaymentStatus,
    string PaymentMethod,
    decimal TotalAmount,
    DateTime CreatedAt,
    DateTime? ExpiresAt,
    IReadOnlyList<OrderLineDto> Items);

public sealed record ReservedProduct(string Name, decimal UnitPrice);

public sealed record OrderPage(IReadOnlyList<OrderDto> Items, int Page, bool HasMore);
