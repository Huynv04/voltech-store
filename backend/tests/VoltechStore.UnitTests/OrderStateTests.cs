using VoltechStore.Domain.Entities;
using VoltechStore.Domain.Enums;
using VoltechStore.Domain.Exceptions;

namespace VoltechStore.UnitTests;

public sealed class OrderStateTests
{
    [Fact]
    public void CodMovesThroughDeliveryAndBecomesPaidOnlyWhenDelivered()
    {
        var order = new Order { PaymentMethod = PaymentMethod.COD };
        Assert.Equal(OrderStatus.Pending, order.OrderStatus);
        order.ConfirmCod();
        Assert.Equal(OrderStatus.Confirmed, order.OrderStatus);
        order.AssignShipper(21);
        order.StartShipping();
        Assert.Equal(OrderStatus.Shipping, order.OrderStatus);
        Assert.Equal(PaymentStatus.Unpaid, order.PaymentStatus);
        Assert.Null(order.DeliveredAt);

        order.MarkAsDelivered();
        Assert.Equal(OrderStatus.Delivered, order.OrderStatus);
        Assert.Equal(PaymentStatus.Paid, order.PaymentStatus);
        Assert.NotNull(order.DeliveredAt);
        order.ConfirmCompleted();
        Assert.Equal(OrderStatus.Completed, order.OrderStatus);
        Assert.Throws<DomainException>(order.Cancel);
        Assert.Equal(OrderStatus.Completed, order.OrderStatus);
    }

    [Fact]
    public void CannotSkipDeliveryOrChangeShipperDuringShipping()
    {
        var order = new Order { PaymentMethod = PaymentMethod.COD };
        Assert.Throws<DomainException>(() => order.AssignShipper(21));
        Assert.Throws<DomainException>(order.MarkAsDelivered);
        order.ConfirmCod();
        Assert.Throws<DomainException>(order.StartShipping);
        order.AssignShipper(21);
        order.AssignShipper(22);
        order.StartShipping();
        Assert.Throws<DomainException>(() => order.AssignShipper(21));
        Assert.Throws<DomainException>(order.ConfirmCompleted);
        Assert.Throws<DomainException>(order.Cancel);
        Assert.Equal(22, order.ShipperId);
        Assert.Equal(OrderStatus.Shipping, order.OrderStatus);
    }

    [Fact]
    public void PaidVnPayOrderIsMarkedForRefundWhenCancelled()
    {
        var order = new Order { PaymentMethod = PaymentMethod.VNPay };
        Assert.Throws<DomainException>(order.ConfirmCod);
        order.MarkAsPaidByVnPay();
        order.MarkAsPaidByVnPay();
        Assert.Equal(OrderStatus.Confirmed, order.OrderStatus);
        Assert.Equal(PaymentStatus.Paid, order.PaymentStatus);
        Assert.Throws<DomainException>(order.MarkPaymentFailed);

        order.Cancel();
        Assert.Equal(OrderStatus.Cancelled, order.OrderStatus);
        Assert.Equal(PaymentStatus.Refunded, order.PaymentStatus);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedPaymentCanOnlyResetWhileWithinTheDeadline(bool expired)
    {
        var order = new Order
        {
            PaymentMethod = PaymentMethod.VNPay,
            ExpiresAt = DateTime.UtcNow.AddHours(expired ? -1 : 1)
        };
        order.MarkPaymentFailed();
        if (expired)
        {
            Assert.Throws<DomainException>(order.ResetPaymentForRetry);
            Assert.Equal(PaymentStatus.Failed, order.PaymentStatus);
        }
        else
        {
            order.ResetPaymentForRetry();
            Assert.Equal(PaymentStatus.Unpaid, order.PaymentStatus);
        }
        Assert.Equal(OrderStatus.Pending, order.OrderStatus);
    }
}
