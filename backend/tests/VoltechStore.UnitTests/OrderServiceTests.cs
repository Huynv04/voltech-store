using Moq;
using VoltechStore.Application.DTOs.Orders;
using VoltechStore.Application.Services;
using VoltechStore.Domain.Entities;
using VoltechStore.Domain.Enums;
using VoltechStore.Domain.Exceptions;

namespace VoltechStore.UnitTests;

public sealed class OrderServiceTests
{
    private const int CustomerId = 4;
    private static readonly CreateOrderRequest Request = new("Test buyer", "0900000000", "Test address", "COD");

    [Theory]
    [InlineData("COD")]
    [InlineData("VNPay")]
    public async Task CheckoutUsesReservedPricesAndPersistsLineSnapshots(string paymentMethod)
    {
        using var db = new ServiceDb();
        SeedCart(db);
        var stock = new MockSequence();
        db.Context.InSequence(stock).Setup(c => c.ReserveOrderStockAsync(10, 3, default))
            .ReturnsAsync(new ReservedProduct("Keyboard", 115_000.75m));
        db.Context.InSequence(stock).Setup(c => c.ReserveOrderStockAsync(20, 2, default))
            .ReturnsAsync(new ReservedProduct("Mouse", 49_900.25m));
        db.Context.Setup(c => c.NextOrderNumberAsync(default)).ReturnsAsync(27L);
        var service = new OrderService(db.Context.Object);

        var result = await service.CreateAsync(CustomerId, Request with { PaymentMethod = paymentMethod }, default);

        Assert.Equal(444_802.75m, result.TotalAmount);
        Assert.EndsWith("-000027", result.OrderCode);
        Assert.Equal(paymentMethod, result.PaymentMethod);
        var expectedExpiry = paymentMethod == "VNPay" ? result.CreatedAt.AddMinutes(15) : (DateTime?)null;
        Assert.Equal(expectedExpiry, result.ExpiresAt);
        Assert.Collection(result.Items,
            line => Assert.Equal(new OrderLineDto(10, "Keyboard", 115_000.75m, 3), line),
            line => Assert.Equal(new OrderLineDto(20, "Mouse", 49_900.25m, 2), line));
        db.Store.ChangeTracker.Clear();
        Assert.Equal(result.TotalAmount, db.Store.Orders.Single().TotalAmount);
        Assert.Equal(result.Items.ToArray(), (await service.GetForCustomerAsync(CustomerId, result.Id, default)).Items.ToArray());
        Assert.Empty(db.Store.CartItems);
        db.VerifyWrites(Times.Once());
    }

    [Fact]
    public async Task StockReservationFailureLeavesTheCartAndDoesNotSaveAnOrder()
    {
        using var db = new ServiceDb();
        SeedCart(db);
        db.Context.Setup(c => c.ReserveOrderStockAsync(10, 3, default))
            .ReturnsAsync(new ReservedProduct("Keyboard", 115_000m));
        db.Context.Setup(c => c.ReserveOrderStockAsync(20, 2, default)).ReturnsAsync((ReservedProduct?)null);

        await Assert.ThrowsAsync<OutOfStockException>(() => new OrderService(db.Context.Object)
            .CreateAsync(CustomerId, Request, default));

        Assert.Empty(db.Store.Orders);
        Assert.Equal(2, db.Store.CartItems.Count());
        db.VerifyWrites(Times.Never());
    }

    [Fact]
    public async Task RepeatedCancellationRestoresStockOnlyOnce()
    {
        using var db = new ServiceDb();
        db.Seed(new Order { Id = 1, UserId = CustomerId, PaymentMethod = PaymentMethod.COD,
            Details = [new OrderDetail { ProductId = 10, Quantity = 3, UnitPriceAtPurchase = 100 }] });
        db.Context.Setup(c => c.LockOrderAsync(1, default)).ReturnsAsync(true);
        db.Context.Setup(c => c.RestoreOrderStockAsync(10, 3, default)).Returns(Task.CompletedTask);
        var service = new OrderService(db.Context.Object);

        Assert.Equal("Cancelled", (await service.CancelAsync(1, CustomerId, false, default)).OrderStatus);
        db.Store.ChangeTracker.Clear();
        Assert.Equal("Cancelled", (await service.CancelAsync(1, CustomerId, false, default)).OrderStatus);

        db.Context.Verify(c => c.RestoreOrderStockAsync(10, 3, default), Times.Once);
        db.Context.Verify(c => c.SaveChangesAsync(default), Times.Once);
        db.Transaction.Verify(tx => tx.CommitAsync(default), Times.Exactly(2));
    }

    private static void SeedCart(ServiceDb db)
    {
        db.Seed(new Cart { UserId = CustomerId, Items = [
            new CartItem { ProductId = 20, Quantity = 2 }, new CartItem { ProductId = 10, Quantity = 3 }
        ] });
        db.Context.Setup(c => c.LockCartOwnerAsync(CustomerId, default)).ReturnsAsync(true);
    }
}
