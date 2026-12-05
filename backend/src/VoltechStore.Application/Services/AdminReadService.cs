using Microsoft.EntityFrameworkCore;
using VoltechStore.Application.DTOs.Orders;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Entities;
using VoltechStore.Domain.Enums;

namespace VoltechStore.Application.Services;

public sealed class AdminReadService(IAppDbContext db)
{
    public async Task<AdminDashboard> DashboardAsync(CancellationToken ct, int? year = null)
    {
        var now = DateTime.UtcNow;
        var start = now.Date.AddDays(-29);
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
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var revenueYear = year ?? now.Year;
        var yearStart = new DateTime(revenueYear, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var nextYear = yearStart.AddYears(1);
        var paid = db.Orders.AsNoTracking().Where(o => o.PaymentStatus == PaymentStatus.Paid);
        var paidYears = await paid.Select(o => o.CreatedAt.Year).Distinct().ToListAsync(ct);
        var revenueYears = paidYears.Append(now.Year).Append(revenueYear).Distinct().OrderDescending().ToArray();
        var totalRevenue = await paid.SumAsync(o => o.TotalAmount, ct);
        var ordersThisMonth = await db.Orders.CountAsync(o => o.CreatedAt >= monthStart && o.CreatedAt < monthStart.AddMonths(1), ct);
        var lowStock = await db.Products.CountAsync(p => p.IsActive && p.StockQuantity <= 5, ct);
        var monthly = await paid.Where(o => o.CreatedAt >= yearStart && o.CreatedAt < nextYear)
            .GroupBy(o => o.CreatedAt.Month)
            .Select(group => new MonthlyRevenue(group.Key, group.Sum(o => o.TotalAmount))).ToListAsync(ct);
        var totalsByMonth = monthly.ToDictionary(month => month.Month, month => month.Total);
        var months = Enumerable.Range(1, 12).Select(month => new MonthlyRevenue(month, totalsByMonth.GetValueOrDefault(month))).ToArray();
        var top = await db.OrderDetails.AsNoTracking()
            .Where(line => line.Order.PaymentStatus == PaymentStatus.Paid)
            .GroupBy(line => line.ProductId)
            .Select(group => new
            {
                Name = group.Max(line => line.ProductNameSnapshot),
                Quantity = group.Sum(line => (long)line.Quantity)
            })
            .OrderByDescending(product => product.Quantity).ThenBy(product => product.Name).Take(5).ToListAsync(ct);
        return new AdminDashboard(revenue.Sum(x => x.Total), orderCount, pending, products,
            days, recent.Select(ToRow).ToArray(), totalRevenue, ordersThisMonth, lowStock, revenueYear, months,
            top.Select(product => new BestSellingProduct(product.Name!, product.Quantity)).ToArray(), revenueYears);
    }

    public async Task<AdminOrderPage> ListAsync(int page, OrderStatus? status, CancellationToken ct,
        string? search = null, PaymentMethod? paymentMethod = null, PaymentStatus? paymentStatus = null)
    {
        const int pageSize = 12;
        var query = db.Orders.AsNoTracking();
        if (status is { } value)
        {
            if (!Enum.IsDefined(value)) throw new ArgumentException("Trạng thái đơn không hợp lệ.");
            query = query.Where(o => o.OrderStatus == value);
        }
        var term = search?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(term))
            query = query.Where(o => o.OrderCode.Contains(term) || o.ReceiverPhone.Contains(term));
        if (paymentMethod is { } method)
        {
            if (!Enum.IsDefined(method)) throw new ArgumentException("Phương thức thanh toán không hợp lệ.");
            query = query.Where(o => o.PaymentMethod == method);
        }
        if (paymentStatus is { } payment)
        {
            if (!Enum.IsDefined(payment)) throw new ArgumentException("Trạng thái thanh toán không hợp lệ.");
            query = query.Where(o => o.PaymentStatus == payment);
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

    private static IOrderedQueryable<Order> Latest(IQueryable<Order> query)
        => query.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id);

    private static AdminOrderRow ToRow(Order o) => new(o.Id, o.OrderCode, o.OrderStatus.ToString(),
        o.PaymentStatus.ToString(), o.PaymentMethod.ToString(), o.TotalAmount, o.CreatedAt, o.ReceiverName, o.ShipperId, o.ReceiverPhone);
}
