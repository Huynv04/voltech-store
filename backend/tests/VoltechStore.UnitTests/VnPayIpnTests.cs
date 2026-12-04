using Moq;
using VoltechStore.Application.Interfaces;
using VoltechStore.Application.Services;
using VoltechStore.Domain.Entities;
using VoltechStore.Domain.Enums;

namespace VoltechStore.UnitTests;

public sealed class VnPayIpnTests
{
    private const string Reference = "test-attempt";
    private const int OrderId = 17;
    private static readonly IReadOnlyDictionary<string, string> Query = new Dictionary<string, string>();
    private static readonly PaymentCallback Successful = new(Reference, 17_500_000L, "00", "00", "9876", "TESTBANK", "20261204150000");

    [Theory]
    [InlineData("00", "00", PaymentStatus.Paid, OrderStatus.Confirmed)]
    [InlineData("00", "02", PaymentStatus.Failed, OrderStatus.Pending)]
    public async Task RepeatedIpnProcessesTheAttemptAndProducesConfirmationAtMostOnce(
        string responseCode, string transactionStatus, PaymentStatus paymentStatus, OrderStatus orderStatus)
    {
        using var db = new ServiceDb();
        SeedAttempt(db);
        var service = Service(db, Successful with { ResponseCode = responseCode, TransactionStatus = transactionStatus });

        var first = await service.ApplyIpnAsync(Query, default);
        db.Store.ChangeTracker.Clear();
        var retry = await service.ApplyIpnAsync(Query, default);

        Assert.Equal("00", first.Code);
        if (paymentStatus == PaymentStatus.Paid)
        {
            Assert.NotNull(first.Confirmed);
            Assert.Equal(OrderId, first.Confirmed.Id);
            Assert.Equal("Paid", first.Confirmed.PaymentStatus);
            Assert.Equal("Confirmed", first.Confirmed.OrderStatus);
        }
        else Assert.Null(first.Confirmed);
        Assert.Equal("02", retry.Code);
        Assert.Null(retry.Confirmed);
        var attempt = db.Store.PaymentTransactions.Single();
        Assert.True(attempt.IsProcessed);
        Assert.Equal("9876", attempt.VnpTransactionNo);
        Assert.Equal(responseCode, attempt.ResponseCode);
        var order = db.Store.Orders.Single();
        Assert.Equal(paymentStatus, order.PaymentStatus);
        Assert.Equal(orderStatus, order.OrderStatus);
        db.VerifyWrites(Times.Once());
    }

    [Theory]
    [InlineData("invalid-signature", "97")]
    [InlineData("unknown-reference", "01")]
    [InlineData("wrong-amount", "04")]
    [InlineData("cancelled", "02")]
    public async Task InvalidOrClosedCallbackDoesNotChangePayment(string scenario, string expectedCode)
    {
        using var db = new ServiceDb();
        SeedAttempt(db, cancelled: scenario == "cancelled");
        var callback = scenario switch
        {
            "invalid-signature" => null,
            "unknown-reference" => Successful with { Reference = "unknown" },
            "wrong-amount" => Successful with { AmountInMinorUnits = 1 },
            _ => Successful
        };

        var result = await Service(db, callback).ApplyIpnAsync(Query, default);

        Assert.Equal(expectedCode, result.Code);
        Assert.Null(result.Confirmed);
        Assert.False(db.Store.PaymentTransactions.Single().IsProcessed);
        Assert.Equal(PaymentStatus.Unpaid, db.Store.Orders.Single().PaymentStatus);
        db.VerifyWrites(Times.Never());
        if (scenario == "invalid-signature")
            db.Context.VerifyGet(c => c.PaymentTransactions, Times.Never);
    }

    private static void SeedAttempt(ServiceDb db, bool cancelled = false)
    {
        var order = new Order { Id = OrderId, PaymentMethod = PaymentMethod.VNPay, TotalAmount = 175_000m };
        if (cancelled) order.Cancel();
        order.PaymentTransactions.Add(new PaymentTransaction { TxnRef = Reference, Amount = order.TotalAmount });
        db.Seed(order);
        db.Context.Setup(c => c.LockOrderAsync(OrderId, default)).ReturnsAsync(true);
    }

    private static VnPayService Service(ServiceDb db, PaymentCallback? callback)
    {
        var gateway = new Mock<IPaymentGateway>(MockBehavior.Strict);
        gateway.Setup(g => g.Verify(Query)).Returns(callback);
        return new VnPayService(db.Context.Object, gateway.Object, new OrderService(db.Context.Object));
    }
}
