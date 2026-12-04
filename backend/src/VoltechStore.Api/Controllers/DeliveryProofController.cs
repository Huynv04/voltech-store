using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VoltechStore.Application.Services;
using VoltechStore.Domain.Enums;

namespace VoltechStore.Api.Controllers;

[ApiController]
[Route("api/orders/{id:int}/proofs")]
[Authorize(Roles = nameof(UserRole.Customer) + "," + nameof(UserRole.Shipper))]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DeliveryProofController(DeliveryProofService proofs) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DeliveryProofPreview>>> List(int id, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) || userId <= 0)
            return Unauthorized();

        return Ok(await proofs.ListAsync(id, userId, User.IsInRole(nameof(UserRole.Shipper)), ct));
    }
}
