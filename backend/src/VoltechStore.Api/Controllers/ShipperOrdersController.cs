using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VoltechStore.Application.DTOs.Orders;
using VoltechStore.Application.Services;
using VoltechStore.Domain.Enums;

namespace VoltechStore.Api.Controllers;

[ApiController]
[Route("api/shipper/orders")]
[Authorize(Roles = nameof(UserRole.Shipper))]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ShipperOrdersController(ShipmentService shipments) : ControllerBase
{
    [HttpGet]
    public Task<ShipperOrderPage> List(CancellationToken ct, [FromQuery] OrderStatus? status,
        [FromQuery, Range(1, 100_000)] int page = 1)
        => shipments.ListAssignedAsync(GetShipperId(), page, status, ct);

    [HttpGet("{id:int}")]
    public Task<ShipperOrderDetail> Get(int id, CancellationToken ct)
        => shipments.GetAssignedAsync(GetShipperId(), id, ct);

    private int GetShipperId()
        => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id > 0
            ? id : throw new UnauthorizedAccessException("Token không có ID Shipper hợp lệ.");
}
