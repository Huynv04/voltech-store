using Microsoft.EntityFrameworkCore;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Enums;
using VoltechStore.Domain.Exceptions;

namespace VoltechStore.Application.Services;

public sealed record DeliveryProofPreview(int Id, string? Url);

public sealed class DeliveryProofService(IAppDbContext db, IDeliveryProofAccess access)
{
    public async Task<IReadOnlyList<DeliveryProofPreview>> ListAsync(
        int orderId, int userId, bool isShipper, CancellationToken ct)
    {
        var orders = db.Orders.AsNoTracking().Where(o => o.Id == orderId);
        orders = isShipper
            ? orders.Where(o => o.ShipperId == userId && o.Shipper != null && o.Shipper.IsActive &&
                o.Shipper.Role == UserRole.Shipper)
            : orders.Where(o => o.UserId == userId);

        var proofs = await orders.Select(o => o.DeliveryProofs.OrderBy(p => p.Id)
                .Select(p => new { p.Id, p.ImageUrl }).ToList())
            .SingleOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Không tìm thấy đơn hàng.");

        return proofs.Select(proof => new DeliveryProofPreview(proof.Id, TryCreateUrl(orderId, proof.ImageUrl)))
            .ToArray();
    }

    public async Task<string> OpenForAdminAsync(int orderId, int proofId, CancellationToken ct)
    {
        var url = await db.DeliveryProofs.AsNoTracking()
            .Where(p => p.OrderId == orderId && p.Id == proofId).Select(p => p.ImageUrl).SingleOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Không tìm thấy ảnh giao hàng của đơn này.");
        return access.CreatePreviewUrl(orderId, url);
    }

    private string? TryCreateUrl(int orderId, string url)
    {
        try { return access.CreatePreviewUrl(orderId, url); }
        catch (ImageUploadException) { return null; }
    }
}
