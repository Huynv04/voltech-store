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
    public Task<AdminDashboard> Dashboard(CancellationToken ct) => admin.DashboardAsync(ct);

    [HttpGet("orders")]
    public Task<AdminOrderPage> Orders(CancellationToken ct, [FromQuery] OrderStatus? status,
        [FromQuery, Range(1, 100_000)] int page = 1) => admin.ListAsync(page, status, ct);

    [HttpGet("orders/{id:int}")]
    public Task<AdminOrderDetail> Detail(int id, CancellationToken ct) => admin.GetAsync(id, ct);

    [HttpGet("shippers")]
    public Task<List<ShipperOption>> Shippers(CancellationToken ct) => admin.FindShippersAsync(ct);

    [HttpGet("orders/{id:int}/proofs/{proofId:int}")]
    public async Task<IActionResult> Proof(int id, int proofId, CancellationToken ct)
        => Ok(new { url = await proofs.OpenForAdminAsync(id, proofId, ct) });
}
