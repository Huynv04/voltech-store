using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VoltechStore.Application.DTOs.Orders;
using VoltechStore.Application.Services;
using VoltechStore.Domain.Enums;

namespace VoltechStore.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = nameof(UserRole.Admin))]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminController(AdminReadService admin, DeliveryProofService proofs) : ControllerBase
{
    [HttpGet("dashboard")]
    public Task<AdminDashboard> Dashboard([FromQuery, Range(1, 9998)] int? year, CancellationToken ct)
        => admin.DashboardAsync(ct, year);

    [HttpGet("orders")]
    public Task<AdminOrderPage> Orders(CancellationToken ct, [FromQuery] OrderStatus? status,
        [FromQuery, Range(1, 100_000)] int page = 1, [FromQuery, StringLength(100)] string? search = null,
        [FromQuery] PaymentMethod? paymentMethod = null, [FromQuery] PaymentStatus? paymentStatus = null)
        => admin.ListAsync(page, status, ct, search, paymentMethod, paymentStatus);

    [HttpGet("orders/{id:int}")]
    public Task<AdminOrderDetail> Detail(int id, CancellationToken ct) => admin.GetAsync(id, ct);

    [HttpGet("shippers")]
    public Task<List<ShipperOption>> Shippers(CancellationToken ct) => admin.FindShippersAsync(ct);

    [HttpGet("orders/{id:int}/proofs/{proofId:int}")]
    public async Task<IActionResult> Proof(int id, int proofId, CancellationToken ct)
        => Ok(new { url = await proofs.OpenForAdminAsync(id, proofId, ct) });
}
