using System.ComponentModel.DataAnnotations;

namespace VoltechStore.Application.DTOs.Cart;

public sealed record AddCartItemRequest(
    [Range(1, int.MaxValue)] int ProductId,
    [Range(1, int.MaxValue)] int Quantity);

public sealed record UpdateCartItemRequest([Range(1, int.MaxValue)] int Quantity);

public sealed record MergeCartRequest(
    [Required, MaxLength(100)] IReadOnlyList<AddCartItemRequest> Items);

public sealed record CartItemDto(
    int ProductId,
    string Name,
    string Slug,
    string ImageUrl,
    int Quantity,
    int AvailableStock,
    decimal UnitPrice,
    bool CanFulfill,
    decimal LineTotal);

public sealed record CartDto(IReadOnlyList<CartItemDto> Items, long TotalQuantity, decimal Subtotal);
