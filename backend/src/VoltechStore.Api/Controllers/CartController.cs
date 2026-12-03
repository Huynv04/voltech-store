using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VoltechStore.Application.DTOs.Cart;
using VoltechStore.Application.Services;
using VoltechStore.Domain.Enums;

namespace VoltechStore.Api.Controllers;

[ApiController]
[Authorize(Roles = nameof(UserRole.Customer))]
[Route("api/cart")]
public sealed class CartController(CartService carts) : ControllerBase
{
    [HttpGet]
    public Task<CartDto> Get(CancellationToken ct)
        => carts.GetAsync(GetUserId(), ct);

    [HttpPost("items")]
    public Task<CartDto> Add(AddCartItemRequest request, CancellationToken ct)
        => carts.AddAsync(GetUserId(), request, ct);

    [HttpPatch("items/{productId:int}")]
    public Task<CartDto> Update(int productId, UpdateCartItemRequest request, CancellationToken ct)
        => carts.UpdateAsync(GetUserId(), productId, request, ct);

    [HttpDelete("items/{productId:int}")]
    public Task<CartDto> Remove(int productId, CancellationToken ct)
        => carts.RemoveAsync(GetUserId(), productId, ct);

    [HttpPost("merge")]
    [RequestSizeLimit(32 * 1024)]
    public Task<CartDto> Merge(MergeCartRequest request, CancellationToken ct)
        => carts.MergeAsync(GetUserId(), request, ct);

    private int GetUserId()
    {
        if (int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id > 0)
            return id;

        throw new UnauthorizedAccessException("Token không có ID tài khoản hợp lệ.");
    }
}
