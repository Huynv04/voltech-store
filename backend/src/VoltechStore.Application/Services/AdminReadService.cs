using Microsoft.EntityFrameworkCore;
using VoltechStore.Application.DTOs.Orders;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Entities;
using VoltechStore.Domain.Enums;

namespace VoltechStore.Application.Services;

public sealed class AdminReadService(IAppDbContext db, IDeliveryProofAccess proofAccess)
{
    public async Task<AdminDashboard> DashboardAsync(CancellationToken ct)
    {
        var start = DateTime.UtcNow.Date.AddDays(-29);
        var window = db.Orders.AsNoTracking().Where(o => o.CreatedAt >= start);
        var revenue = await window.Where(o => o.PaymentStatus == PaymentStatus.Paid)
            .GroupBy(o => o.CreatedAt.Date)
            .Select(g => new DailyRevenue(g.Key, g.Sum(o => o.TotalAmount))).ToListAsync(ct);
        var byDate = revenue.ToDictionary(x => x.Date.Date, x => x.Total);
        var days = Enumerable.Range(0, 30).Select(offset =>
        {
            var date = start.AddDays(offset);
            return new DailyRevenue(date, byDate.GetValueOrDefault(date));
        }).ToArray();
        var orderCount = await window.CountAsync(ct);
        var pending = await db.Orders.CountAsync(o => o.OrderStatus == OrderStatus.Pending, ct);
        var products = await db.Products.CountAsync(p => p.IsActive, ct);
        var recent = await Latest(db.Orders.AsNoTracking()).Take(5).ToListAsync(ct);
        return new AdminDashboard(revenue.Sum(x => x.Total), orderCount, pending, products,
            days, recent.Select(ToRow).ToArray());
    }

    public async Task<AdminOrderPage> ListAsync(int page, OrderStatus? status, CancellationToken ct)
    {
        const int pageSize = 12;
        var query = db.Orders.AsNoTracking();
        if (status is { } value)
        {
            if (!Enum.IsDefined(value)) throw new ArgumentException("Trạng thái đơn không hợp lệ.");
            query = query.Where(o => o.OrderStatus == value);
        }
        var items = await Latest(query).Skip((page - 1) * pageSize).Take(pageSize + 1).ToListAsync(ct);
        return new AdminOrderPage(items.Take(pageSize).Select(ToRow).ToArray(), page, items.Count > pageSize);
    }

    public async Task<AdminOrderDetail> GetAsync(int id, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking().Include(o => o.Shipper)
            .Include(o => o.Details)
            .SingleOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy đơn hàng.");
        var proofs = await db.DeliveryProofs.AsNoTracking().Where(p => p.OrderId == id).OrderBy(p => p.Id)
            .Select(p => new DeliveryProofInfo(p.Id, p.UploadedAt)).ToListAsync(ct);
        return new AdminOrderDetail(OrderService.ToDto(order), order.ReceiverName, order.ReceiverPhone,
            order.ShippingAddress, order.OrderNote, order.ShipperId, order.Shipper?.FullName, order.DeliveredAt,
            proofs);
    }

    public Task<List<ShipperOption>> FindShippersAsync(CancellationToken ct)
        => db.Users.AsNoTracking().Where(u => u.Role == UserRole.Shipper && u.IsActive)
            .OrderBy(u => u.FullName).ThenBy(u => u.Id).Select(u => new ShipperOption(u.Id, u.FullName)).ToListAsync(ct);

    public async Task<string> OpenProofAsync(int orderId, int proofId, CancellationToken ct)
    {
        var url = await db.DeliveryProofs.AsNoTracking()
            .Where(p => p.OrderId == orderId && p.Id == proofId).Select(p => p.ImageUrl).SingleOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Không tìm thấy ảnh giao hàng của đơn này.");
        return proofAccess.CreatePreviewUrl(orderId, url);
    }

    private static IOrderedQueryable<Order> Latest(IQueryable<Order> query)
        => query.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id);

    private static AdminOrderRow ToRow(Order o) => new(o.Id, o.OrderCode, o.OrderStatus.ToString(),
        o.PaymentStatus.ToString(), o.PaymentMethod.ToString(), o.TotalAmount, o.CreatedAt, o.ReceiverName, o.ShipperId);
}
