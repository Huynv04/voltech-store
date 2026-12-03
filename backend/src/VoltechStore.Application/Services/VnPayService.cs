using Microsoft.EntityFrameworkCore;
using VoltechStore.Application.DTOs.Orders;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Entities;
using VoltechStore.Domain.Enums;
using VoltechStore.Domain.Exceptions;

namespace VoltechStore.Application.Services;

public sealed class VnPayService(IAppDbContext db, IPaymentGateway gateway, OrderService orders)
{
    public bool IsConfigured => gateway.IsConfigured;

    public async Task<string> CreateLinkAsync(int id, int userId, string ipAddress, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await db.LockOrderAsync(id, ct))
            throw new KeyNotFoundException("Không tìm thấy đơn hàng.");
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == id && o.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy đơn hàng.");
        var now = DateTime.UtcNow;
        if (order.OrderStatus != OrderStatus.Pending || order.PaymentMethod != PaymentMethod.VNPay ||
            order.PaymentStatus == PaymentStatus.Paid || order.ExpiresAt is not { } expiry || expiry <= now)
            throw new ConflictException("Đơn hàng không còn trong thời hạn thanh toán VNPay.");

        // Dùng lại lần thanh toán chưa có IPN cuối cùng để tránh nhiều link đang hoạt động cho cùng đơn.
        var attempt = await db.PaymentTransactions.Where(p => p.OrderId == id && !p.IsProcessed)
            .OrderByDescending(p => p.Id).FirstOrDefaultAsync(ct);
        if (attempt is null)
        {
            order.ResetPaymentForRetry();
            attempt = new PaymentTransaction
            {
                OrderId = id, TxnRef = Guid.NewGuid().ToString("N"), Amount = order.TotalAmount, CreatedAt = now
            };
            db.PaymentTransactions.Add(attempt);
            await db.SaveChangesAsync(ct);
        }

        var url = gateway.CreateUrl(attempt.TxnRef, order.OrderCode, attempt.Amount, attempt.CreatedAt, expiry, ipAddress);
        await transaction.CommitAsync(ct);
        return url;
    }

    public async Task<OrderDto> ReadReturnAsync(int userId, IReadOnlyDictionary<string, string> query, CancellationToken ct)
    {
        var callback = gateway.Verify(query) ?? throw new ArgumentException("Kết quả trả về VNPay không hợp lệ.");
        var attempt = await db.PaymentTransactions.AsNoTracking()
            .SingleOrDefaultAsync(p => p.TxnRef == callback.Reference && p.Order.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy giao dịch.");
        if (callback.AmountInMinorUnits != attempt.Amount * 100)
            throw new ArgumentException("Số tiền VNPay không khớp giao dịch.");

        return await orders.GetForCustomerAsync(userId, attempt.OrderId, ct);
    }

    public async Task<(string Code, string Message, OrderDto? Confirmed)> ApplyIpnAsync(
        IReadOnlyDictionary<string, string> query, CancellationToken ct)
    {
        var callback = gateway.Verify(query);
        if (callback is null) return ("97", "Invalid signature", null);

        var id = await db.PaymentTransactions.Where(p => p.TxnRef == callback.Reference)
            .Select(p => (int?)p.OrderId).SingleOrDefaultAsync(ct);
        if (id is null) return ("01", "Order not found", null);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await db.LockOrderAsync(id.Value, ct)) return ("01", "Order not found", null);
        var attempt = await db.PaymentTransactions.SingleOrDefaultAsync(p => p.TxnRef == callback.Reference, ct);
        if (attempt is null) return ("01", "Order not found", null);

        var order = await db.Orders.Include(o => o.Details).SingleAsync(o => o.Id == id, ct);
        if (callback.AmountInMinorUnits != attempt.Amount * 100 || attempt.Amount != order.TotalAmount)
            return ("04", "Invalid amount", null);
        if (attempt.IsProcessed || order.OrderStatus != OrderStatus.Pending ||
            order.PaymentMethod != PaymentMethod.VNPay || order.PaymentStatus == PaymentStatus.Paid)
            return ("02", "Order already confirmed or closed", null);

        attempt.IsProcessed = true;
        attempt.ResponseCode = callback.ResponseCode;
        attempt.VnpTransactionNo = callback.ProviderTransactionNo;
        attempt.BankCode = callback.BankCode;
        attempt.PayDate = callback.PayDate;
        if (callback.Succeeded) order.MarkAsPaidByVnPay();
        else order.MarkPaymentFailed();

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ("00", "Confirm success", callback.Succeeded ? OrderService.ToDto(order) : null);
    }
}
