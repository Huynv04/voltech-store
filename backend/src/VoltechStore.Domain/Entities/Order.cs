// Entities/Order.cs
using VoltechStore.Domain.Enums;
using VoltechStore.Domain.Exceptions;

namespace VoltechStore.Domain.Entities;

public class Order
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int? ShipperId { get; private set; }
    public string OrderCode { get; set; } = string.Empty;

    // Dùng private set để ép mọi luồng phải đi qua phương thức kiểm soát State Machine
    public OrderStatus OrderStatus { get; private set; } = OrderStatus.Pending;
    public PaymentStatus PaymentStatus { get; private set; } = PaymentStatus.Unpaid;
    public PaymentMethod PaymentMethod { get; set; }

    public decimal TotalAmount { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? DeliveredAt { get; private set; }

    public string ReceiverName { get; set; } = string.Empty;
    public string ReceiverPhone { get; set; } = string.Empty;
    public string ShippingAddress { get; set; } = string.Empty;
    public string? OrderNote { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public User Customer { get; set; } = null!;
    public User? Shipper { get; set; }
    public ICollection<OrderDetail> Details { get; set; } = [];
    public ICollection<PaymentTransaction> PaymentTransactions { get; set; } = [];
    public ICollection<DeliveryProof> DeliveryProofs { get; set; } = [];

    // =========================================================================
    // STATE MACHINE & DOMAIN BEHAVIORS
    // =========================================================================

    public void TransitionTo(OrderStatus newStatus)
    {
        var allowed = (OrderStatus, newStatus) switch
        {
            (OrderStatus.Pending,   OrderStatus.Confirmed) => true,
            (OrderStatus.Pending,   OrderStatus.Cancelled) => true,
            (OrderStatus.Confirmed, OrderStatus.Shipping)  => true,
            (OrderStatus.Confirmed, OrderStatus.Cancelled) => true,
            (OrderStatus.Shipping,  OrderStatus.Delivered) => true,
            (OrderStatus.Delivered, OrderStatus.Completed) => true,
            _ => false
        };

        if (!allowed)
            throw new DomainException(
                $"Không thể chuyển trạng thái đơn hàng từ '{OrderStatus}' sang '{newStatus}'.");

        OrderStatus = newStatus;
        UpdatedAt = DateTime.UtcNow;
    }

    // Gọi khi Admin duyệt đơn COD
    public void ConfirmCod()
    {
        if (PaymentMethod != PaymentMethod.COD)
            throw new DomainException("Chỉ được duyệt thủ công đối với đơn hàng COD.");

        TransitionTo(OrderStatus.Confirmed);
    }

    // Gọi duy nhất từ VNPay IPN endpoint sau khi xác thực HMAC-SHA512 & đối chiếu số tiền
    public void MarkAsPaidByVnPay()
    {
        if (PaymentStatus == PaymentStatus.Paid)
            return;

        PaymentStatus = PaymentStatus.Paid;
        TransitionTo(OrderStatus.Confirmed);
    }

    public void MarkPaymentFailed()
    {
        if (PaymentStatus == PaymentStatus.Paid)
            throw new DomainException("Đơn hàng đã thanh toán, không thể chuyển sang thất bại.");

        PaymentStatus = PaymentStatus.Failed;
        UpdatedAt = DateTime.UtcNow;
    }

    public void ResetPaymentForRetry()
    {
        if (OrderStatus != OrderStatus.Pending || PaymentMethod != PaymentMethod.VNPay || PaymentStatus == PaymentStatus.Paid)
            throw new DomainException("Đơn hàng không đủ điều kiện thanh toán lại.");

        if (ExpiresAt.HasValue && ExpiresAt.Value <= DateTime.UtcNow)
            throw new DomainException("Đơn hàng đã quá thời hạn 15 phút thanh toán.");

        PaymentStatus = PaymentStatus.Unpaid;
        UpdatedAt = DateTime.UtcNow;
    }

    // BR-07 & EC-13: Chỉ cho phép gán hoặc đổi Shipper khi đơn đang ở Confirmed
    public void AssignShipper(int shipperId)
    {
        if (OrderStatus != OrderStatus.Confirmed)
            throw new DomainException(
                "Chỉ có thể gán hoặc đổi Shipper khi đơn hàng đang ở trạng thái 'Confirmed'.");

        ShipperId = shipperId;
        UpdatedAt = DateTime.UtcNow;
    }

    public void StartShipping()
    {
        if (ShipperId is null)
            throw new DomainException("Đơn hàng chưa được gán Shipper.");

        TransitionTo(OrderStatus.Shipping);
    }

    // BR-05 & luồng COD: Ghi nhận DeliveredAt (cho Auto-Complete 3 ngày) và chốt Paid nếu là COD
    public void MarkAsDelivered()
    {
        TransitionTo(OrderStatus.Delivered);
        DeliveredAt = DateTime.UtcNow;

        if (PaymentMethod == PaymentMethod.COD)
            PaymentStatus = PaymentStatus.Paid;
    }

    public void ConfirmCompleted()
    {
        TransitionTo(OrderStatus.Completed);
    }

    // Hủy đơn (Customer, Admin hoặc Background Worker)
    public void Cancel()
    {
        TransitionTo(OrderStatus.Cancelled);

        // Nếu Admin hủy đơn VNPay đã thanh toán → đánh dấu hoàn tiền thủ công
        if (PaymentMethod == PaymentMethod.VNPay && PaymentStatus == PaymentStatus.Paid)
            PaymentStatus = PaymentStatus.Refunded;
    }
}