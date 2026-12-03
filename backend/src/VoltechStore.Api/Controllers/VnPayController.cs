using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VoltechStore.Api.Hubs;
using VoltechStore.Application.DTOs.Orders;
using VoltechStore.Application.Services;
using VoltechStore.Domain.Enums;

namespace VoltechStore.Api.Controllers;

[ApiController]
[Route("api/payments/vnpay")]
[Authorize(Roles = nameof(UserRole.Customer))]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class VnPayController(
    VnPayService payments, OrderNotifications notifications, ILogger<VnPayController> logger) : ControllerBase
{
    [HttpPost("repay/{id:int}")]
    public async Task<IActionResult> Repay(int id, CancellationToken ct)
    {
        if (!payments.IsConfigured)
            return Problem(statusCode: 503, detail: "VNPay Sandbox chưa được cấu hình.");

        var address = HttpContext.Connection.RemoteIpAddress;
        var ip = address?.IsIPv4MappedToIPv6 == true ? address.MapToIPv4().ToString() : address?.ToString();
        var paymentUrl = await payments.CreateLinkAsync(id, GetUserId(), ip ?? "127.0.0.1", ct);
        return Ok(new { paymentUrl });
    }

    [HttpGet("return")]
    public Task<OrderDto> Return(CancellationToken ct)
        => payments.ReadReturnAsync(GetUserId(), ReadQuery() ?? new Dictionary<string, string>(), ct);

    [AllowAnonymous]
    [HttpGet("ipn")]
    public async Task<ActionResult<IpnResponse>> Ipn(CancellationToken ct)
    {
        if (!payments.IsConfigured)
            return new IpnResponse("99", "Payment gateway not configured");
        var query = ReadQuery();
        if (query is null)
            return new IpnResponse("97", "Invalid signature");
        try
        {
            var (code, message, confirmed) = await payments.ApplyIpnAsync(query, ct);
            if (confirmed is not null)
                await notifications.NewOrderAsync(confirmed);
            return new IpnResponse(code, message);
        }
        catch (Exception error) when (!ct.IsCancellationRequested)
        {
            logger.LogError(error, "VNPay IPN processing failed");
            return new IpnResponse("99", "Unknown error");
        }
    }

    private Dictionary<string, string>? ReadQuery()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, values) in Request.Query)
        {
            if (!key.StartsWith("vnp_", StringComparison.Ordinal))
                continue;
            if (values.Count != 1 || values[0] is not { } value)
                return null;
            result.Add(key, value);
        }
        return result;
    }

    private int GetUserId() => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id > 0
        ? id : throw new UnauthorizedAccessException("Token không có ID tài khoản hợp lệ.");
}

public sealed record IpnResponse(
    [property: JsonPropertyName("RspCode")] string Code,
    [property: JsonPropertyName("Message")] string Message);
