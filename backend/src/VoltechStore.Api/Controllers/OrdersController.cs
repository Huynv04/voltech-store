using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VoltechStore.Api.Hubs;
using VoltechStore.Application.DTOs.Orders;
using VoltechStore.Application.Services;
using VoltechStore.Domain.Enums;

namespace VoltechStore.Api.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize(Roles = nameof(UserRole.Customer) + "," + nameof(UserRole.Admin))]
public sealed class OrdersController(
    OrderService orders, IValidator<CreateOrderRequest> validator, OrderNotifications notifications,
    VnPayService payments) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = nameof(UserRole.Customer))]
    public Task<OrderPage> List(CancellationToken ct, [FromQuery, Range(1, 100_000)] int page = 1)
        => orders.ListForCustomerAsync(GetUserId(), page, ct);

    [HttpGet("{id:int}")]
    [Authorize(Roles = nameof(UserRole.Customer))]
    public Task<OrderDto> Get(int id, CancellationToken ct)
        => orders.GetForCustomerAsync(GetUserId(), id, ct);

    [HttpPost]
    [Authorize(Roles = nameof(UserRole.Customer))]
    public async Task<ActionResult<OrderDto>> Create(CreateOrderRequest request, CancellationToken ct)
    {
        var result = await validator.ValidateAsync(request, ct);
        if (!result.IsValid)
            return ValidationProblem(new ValidationProblemDetails(result.ToDictionary()));

        if (request.PaymentMethod == nameof(PaymentMethod.VNPay) && !payments.IsConfigured)
            return Problem(statusCode: 503, detail: "VNPay Sandbox chưa được cấu hình. Bạn có thể chọn COD.");

        var order = await orders.CreateAsync(GetUserId(), request, ct);
        if (order.PaymentMethod == nameof(PaymentMethod.COD))
            await notifications.NewOrderAsync(order);

        return StatusCode(StatusCodes.Status201Created, order);
    }

    [HttpPatch("{id:int}/cancel")]
    public Task<OrderDto> Cancel(int id, CancellationToken ct)
        => orders.CancelAsync(id, GetUserId(), User.IsInRole(nameof(UserRole.Admin)), ct);

    [HttpPatch("{id:int}/complete")]
    public Task<OrderDto> Complete(int id, CancellationToken ct)
        => orders.CompleteAsync(id, GetUserId(), User.IsInRole(nameof(UserRole.Admin)), ct);

    private int GetUserId()
    {
        if (int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id > 0)
            return id;

        throw new UnauthorizedAccessException("Token không có ID tài khoản hợp lệ.");
    }
}
