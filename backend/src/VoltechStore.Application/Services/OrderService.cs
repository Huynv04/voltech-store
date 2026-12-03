using Microsoft.EntityFrameworkCore;
using VoltechStore.Application.DTOs.Orders;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Entities;
using VoltechStore.Domain.Enums;
using VoltechStore.Domain.Exceptions;

namespace VoltechStore.Application.Services;

public sealed class OrderService(IAppDbContext db)
{
    private const decimal MaxOrderAmount = 9_999_999_999_999_999.99m;

    public async Task<OrderPage> ListForCustomerAsync(int userId, int page, CancellationToken ct)
    {
        const int pageSize = 10;
        var orders = await db.Orders.AsNoTracking().Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Skip((page - 1) * pageSize).Take(pageSize + 1).Include(o => o.Details).ToListAsync(ct);
        return new OrderPage(orders.Take(pageSize).Select(ToDto).ToArray(), page, orders.Count > pageSize);
    }

    public async Task<OrderDto> GetForCustomerAsync(int userId, int id, CancellationToken ct)
        => ToDto(await db.Orders.AsNoTracking().Include(o => o.Details)
            .SingleOrDefaultAsync(o => o.UserId == userId && o.Id == id, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy đơn hàng."));

    public async Task<OrderDto> CreateAsync(int userId, CreateOrderRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Cùng khóa với CartService để checkout và sửa giỏ của một tài khoản chạy tuần tự.
        if (!await db.LockCartOwnerAsync(userId, ct))
            throw new UnauthorizedAccessException("Không tìm thấy tài khoản.");

        var cart = await db.Carts.Include(c => c.Items).SingleOrDefaultAsync(c => c.UserId == userId, ct);
        if (cart is null || cart.Items.Count == 0)
            throw new ConflictException("Giỏ hàng đang trống.");

        var paymentMethod = request.PaymentMethod switch
        {
            nameof(PaymentMethod.COD) => PaymentMethod.COD,
            nameof(PaymentMethod.VNPay) => PaymentMethod.VNPay,
            _ => throw new ArgumentException("Phương thức thanh toán không hợp lệ.")
        };
        var order = new Order
        {
            UserId = userId,
            ReceiverName = request.ReceiverName.Trim(),
            ReceiverPhone = request.ReceiverPhone.Trim(),
            ShippingAddress = request.ShippingAddress.Trim(),
            OrderNote = request.OrderNote?.Trim(),
            PaymentMethod = paymentMethod
        };

        // Tất cả luồng cập nhật tồn kho của đơn lấy khóa sản phẩm theo cùng thứ tự.
        foreach (var item in cart.Items.OrderBy(i => i.ProductId))
        {
            var snapshot = await db.ReserveOrderStockAsync(item.ProductId, item.Quantity, ct);
            if (snapshot is null)
            {
                var name = await db.Products.IgnoreQueryFilters().Where(p => p.Id == item.ProductId)
                    .Select(p => p.Name).SingleOrDefaultAsync(ct);
                throw new OutOfStockException(item.ProductId, name ?? $"#{item.ProductId}");
            }

            order.Details.Add(new OrderDetail
            {
                ProductId = item.ProductId,
                ProductNameSnapshot = snapshot.Name,
                UnitPriceAtPurchase = snapshot.UnitPrice,
                Quantity = item.Quantity
            });
            order.TotalAmount += snapshot.UnitPrice * item.Quantity;
            if (order.TotalAmount > MaxOrderAmount)
                throw new ArgumentException("Tổng tiền vượt giới hạn của đơn hàng.");
        }

        var number = await db.NextOrderNumberAsync(ct);
        var now = DateTime.UtcNow;
        order.OrderCode = FormattableString.Invariant($"ORD-{now:yyyyMMdd}-{number:D6}");
        order.CreatedAt = order.UpdatedAt = now;
        order.ExpiresAt = paymentMethod == PaymentMethod.VNPay ? now.AddMinutes(15) : null;
        db.Orders.Add(order);
        db.CartItems.RemoveRange(cart.Items);
        cart.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ToDto(order);
    }

    public async Task<OrderDto> CancelAsync(int id, int actorId, bool isAdmin, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var order = await GetLockedOrderAsync(id, actorId, isAdmin, ct);
        if (order.OrderStatus != OrderStatus.Cancelled)
        {
            var pending = order.OrderStatus == OrderStatus.Pending;
            var canCancel = isAdmin
                ? pending || order.OrderStatus == OrderStatus.Confirmed
                : pending && order.PaymentStatus != PaymentStatus.Paid;
            if (!canCancel)
                throw new ConflictException("Đơn hàng hiện không đủ điều kiện hủy.");

            await CancelAndRestoreStockAsync(order, ct);
        }
        await transaction.CommitAsync(ct);
        return ToDto(order);
    }

    public async Task<OrderDto> CompleteAsync(int id, int actorId, bool isAdmin, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var order = await GetLockedOrderAsync(id, actorId, isAdmin, ct);
        if (order.OrderStatus != OrderStatus.Completed)
        {
            if (order.OrderStatus != OrderStatus.Delivered)
                throw new ConflictException("Chỉ hoàn tất được đơn đã giao.");

            order.ConfirmCompleted();
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return ToDto(order);
    }

    private async Task<Order> GetLockedOrderAsync(int id, int actorId, bool isAdmin, CancellationToken ct)
    {
        if (!await db.LockOrderAsync(id, ct))
            throw new KeyNotFoundException("Không tìm thấy đơn hàng.");

        return await db.Orders.Include(o => o.Details)
            .SingleOrDefaultAsync(o => o.Id == id && (isAdmin || o.UserId == actorId), ct)
            ?? throw new KeyNotFoundException("Không tìm thấy đơn hàng.");
    }

    public Task<List<int>> FindExpiredAsync(DateTime cutoff, int afterId, int limit, CancellationToken ct)
        => ReadBatchAsync(ExpiredOrders(cutoff), afterId, limit, ct);

    public Task<List<int>> FindDeliveredBeforeAsync(DateTime cutoff, int afterId, int limit, CancellationToken ct)
        => ReadBatchAsync(DeliveredOrders(cutoff), afterId, limit, ct);

    public async Task<bool> TryExpireAsync(int id, DateTime cutoff, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await db.LockOrderAsync(id, ct))
            return false;

        // Kiểm tra lại sau khi khóa, vì API hủy hoặc thanh toán có thể vừa cập nhật đơn.
        var order = await ExpiredOrders(cutoff).Include(o => o.Details)
            .SingleOrDefaultAsync(o => o.Id == id, ct);
        if (order is null)
            return false;

        await CancelAndRestoreStockAsync(order, ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public async Task<bool> TryAutoCompleteAsync(int id, DateTime cutoff, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await db.LockOrderAsync(id, ct))
            return false;

        var order = await DeliveredOrders(cutoff).SingleOrDefaultAsync(o => o.Id == id, ct);
        if (order is null)
            return false;

        order.ConfirmCompleted();
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private IQueryable<Order> ExpiredOrders(DateTime cutoff)
        => db.Orders.Where(o => o.OrderStatus == OrderStatus.Pending &&
                               o.PaymentMethod == PaymentMethod.VNPay &&
                               o.PaymentStatus != PaymentStatus.Paid &&
                               o.ExpiresAt <= cutoff);

    private IQueryable<Order> DeliveredOrders(DateTime cutoff)
        => db.Orders.Where(o => o.OrderStatus == OrderStatus.Delivered && o.DeliveredAt <= cutoff);

    private static Task<List<int>> ReadBatchAsync(IQueryable<Order> query, int afterId, int limit, CancellationToken ct)
        => query.Where(o => o.Id > afterId).OrderBy(o => o.Id).Take(limit).Select(o => o.Id).ToListAsync(ct);

    private async Task CancelAndRestoreStockAsync(Order order, CancellationToken ct)
    {
        order.Cancel();
        foreach (var item in order.Details.OrderBy(d => d.ProductId))
            await db.RestoreOrderStockAsync(item.ProductId, item.Quantity, ct);

        await db.SaveChangesAsync(ct);
    }

    internal static OrderDto ToDto(Order order) => new(
        order.Id, order.OrderCode, order.OrderStatus.ToString(), order.PaymentStatus.ToString(),
        order.PaymentMethod.ToString(), order.TotalAmount, order.CreatedAt, order.ExpiresAt,
        order.Details.OrderBy(d => d.ProductId).Select(d => new OrderLineDto(
            d.ProductId, d.ProductNameSnapshot, d.UnitPriceAtPurchase, d.Quantity)).ToArray());
}
