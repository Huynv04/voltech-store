using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VoltechStore.Application.DTOs.Orders;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Entities;
using VoltechStore.Domain.Enums;
using VoltechStore.Domain.Exceptions;

namespace VoltechStore.Application.Services;

public sealed class ShipmentService(
    IAppDbContext db, IDeliveryProofUploader uploader, ILogger<ShipmentService> logger)
{
    public Task<ShipmentDto> ConfirmCodAsync(int id, CancellationToken ct)
        => UpdateAsync(id, order =>
        {
            order.ConfirmCod();
            return Task.CompletedTask;
        }, ct);

    public Task<ShipmentDto> AssignAsync(int id, int shipperId, CancellationToken ct)
        => UpdateAsync(id, async order =>
        {
            if (order.OrderStatus != OrderStatus.Confirmed)
                throw new DomainException("Chỉ có thể gán hoặc đổi Shipper cho đơn đã xác nhận.");

            if (!await db.Users.AnyAsync(u => u.Id == shipperId && u.IsActive && u.Role == UserRole.Shipper, ct))
                throw new ArgumentException("Shipper phải tồn tại, đang hoạt động và có vai trò Shipper.");

            order.AssignShipper(shipperId);
        }, ct);

    public Task<ShipmentDto> StartAsync(int id, int shipperId, CancellationToken ct)
        => UpdateAsync(id, async order =>
        {
            await EnsureAssignedShipperAsync(order, shipperId, ct);
            order.StartShipping();
        }, ct);

    public async Task<(ShipmentDto Shipment, int CustomerId)> DeliverAsync(int id, int shipperId,
        IReadOnlyList<DeliveryProofUpload> files, CancellationToken ct)
    {
        if (files.Count is < 1 or > 5)
            throw new ArgumentException("Cần từ 1 đến 5 ảnh xác nhận giao hàng.");

        var candidate = await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy đơn hàng.");
        await EnsureCanDeliverAsync(candidate, shipperId, ct);

        var uploaded = new List<UploadedDeliveryProof>(files.Count);
        var commitStarted = false;
        try
        {
            // Không giữ khóa PostgreSQL trong lúc gọi Cloudinary.
            foreach (var file in files)
                uploaded.Add(await uploader.UploadAsync(id, file, ct));

            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var order = await GetLockedAsync(id, ct);
            await EnsureCanDeliverAsync(order, shipperId, ct);
            order.MarkAsDelivered();
            foreach (var image in uploaded)
            {
                order.DeliveryProofs.Add(new DeliveryProof
                {
                    ShipperId = shipperId,
                    ImageUrl = image.Url,
                    UploadedAt = order.DeliveredAt!.Value
                });
            }

            await db.SaveChangesAsync(ct);
            commitStarted = true;
            await transaction.CommitAsync(ct);
            return (ToDto(order), order.UserId);
        }
        catch
        {
            // Nếu kết quả commit không xác định, giữ ảnh để tránh xóa ảnh đã được DB tham chiếu.
            if (!commitStarted)
            {
                using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                foreach (var image in uploaded)
                {
                    try { await uploader.DeleteAsync(image, cleanup.Token); }
                    catch (Exception error)
                    {
                        logger.LogWarning("PoD cleanup failed for order {OrderId}: {ErrorType}", id, error.GetType().Name);
                    }
                }
            }
            throw;
        }
    }

    private async Task<ShipmentDto> UpdateAsync(int id, Func<Order, Task> update, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var order = await GetLockedAsync(id, ct);
        await update(order);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ToDto(order);
    }

    private async Task<Order> GetLockedAsync(int id, CancellationToken ct)
    {
        if (!await db.LockOrderAsync(id, ct))
            throw new KeyNotFoundException("Không tìm thấy đơn hàng.");
        return await db.Orders.Include(o => o.DeliveryProofs).SingleAsync(o => o.Id == id, ct);
    }

    private async Task EnsureAssignedShipperAsync(Order order, int shipperId, CancellationToken ct)
    {
        if (order.ShipperId != shipperId ||
            !await db.Users.AnyAsync(u => u.Id == shipperId && u.IsActive && u.Role == UserRole.Shipper, ct))
            throw new ForbiddenException("Bạn không có quyền cập nhật đơn hàng này.");
    }

    private async Task EnsureCanDeliverAsync(Order order, int shipperId, CancellationToken ct)
    {
        await EnsureAssignedShipperAsync(order, shipperId, ct);
        if (order.OrderStatus != OrderStatus.Shipping)
            throw new DomainException("Chỉ có thể xác nhận giao đơn đang ở trạng thái Shipping.");
    }

    private static ShipmentDto ToDto(Order order) => new(
        order.Id, order.OrderCode, order.OrderStatus.ToString(), order.PaymentStatus.ToString(),
        order.ShipperId, order.DeliveredAt, order.DeliveryProofs.Count);
}
