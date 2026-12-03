using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VoltechStore.Api.Extensions;
using VoltechStore.Api.Hubs;
using VoltechStore.Application.DTOs.Orders;
using VoltechStore.Application.Interfaces;
using VoltechStore.Application.Services;
using VoltechStore.Domain.Enums;

namespace VoltechStore.Api.Controllers;

[ApiController]
[Route("api/orders/{id:int}")]
public sealed class ShipmentsController(ShipmentService shipments, OrderNotifications notifications) : ControllerBase
{
    private const int MaxImageBytes = 10 * 1024 * 1024;
    private const int MaxRequestBytes = 5 * MaxImageBytes + 64 * 1024;

    [HttpPatch("confirm")]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public Task<ShipmentDto> Confirm(int id, CancellationToken ct)
        => shipments.ConfirmCodAsync(id, ct);

    [HttpPatch("assign-shipper")]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<ShipmentDto> Assign(int id, AssignShipperRequest request, CancellationToken ct)
    {
        var shipment = await shipments.AssignAsync(id, request.ShipperId, ct);
        await notifications.AssignedAsync(shipment, request.ShipperId);
        return shipment;
    }

    [HttpPatch("start-shipping")]
    [Authorize(Roles = nameof(UserRole.Shipper))]
    public Task<ShipmentDto> Start(int id, CancellationToken ct)
        => shipments.StartAsync(id, GetUserId(), ct);

    [HttpPatch("delivered")]
    [Authorize(Roles = nameof(UserRole.Shipper))]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public async Task<ActionResult<ShipmentDto>> Deliver(int id, [FromForm] DeliveryProofForm form, CancellationToken ct)
    {
        if (form.Files.Count is < 1 or > 5 || form.Files.Any(file => file.Length == 0))
            return Problem(statusCode: 400, detail: "Cần từ 1 đến 5 ảnh PoD, mỗi ảnh phải có dữ liệu.");
        if (form.Files.Any(file => file.Length > MaxImageBytes))
            return Problem(statusCode: 413, detail: "Mỗi ảnh PoD không được vượt quá 10 MB.");

        var images = new List<DeliveryProofUpload>(form.Files.Count);
        foreach (var file in form.Files)
        {
            await using var stream = file.OpenReadStream();
            var extension = await UploadImageFormat.DetectAsync(stream, ct);
            if (extension is null)
                return Problem(statusCode: 415, detail: "Chỉ hỗ trợ ảnh PoD JPEG, PNG hoặc WebP.");

            images.Add(new DeliveryProofUpload(file.OpenReadStream, extension));
        }
        var (shipment, customerId) = await shipments.DeliverAsync(id, GetUserId(), images, ct);
        await notifications.DeliveredAsync(shipment, customerId);
        return Ok(shipment);
    }

    private int GetUserId()
    {
        if (int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id > 0)
            return id;

        throw new UnauthorizedAccessException("Token không có ID tài khoản hợp lệ.");
    }
}

public sealed class DeliveryProofForm
{
    public List<IFormFile> Files { get; set; } = [];
}
