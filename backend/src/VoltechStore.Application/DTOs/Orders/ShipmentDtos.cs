using System.ComponentModel.DataAnnotations;

namespace VoltechStore.Application.DTOs.Orders;

public sealed record AssignShipperRequest([Range(1, int.MaxValue)] int ShipperId);

public sealed record ShipmentDto(
    int Id, string OrderCode, string OrderStatus, string PaymentStatus,
    int? ShipperId, DateTime? DeliveredAt, int ProofCount);
