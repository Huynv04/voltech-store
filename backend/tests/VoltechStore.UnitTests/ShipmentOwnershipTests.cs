using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VoltechStore.Application.Interfaces;
using VoltechStore.Application.Services;
using VoltechStore.Domain.Entities;
using VoltechStore.Domain.Enums;
using VoltechStore.Domain.Exceptions;

namespace VoltechStore.UnitTests;

public sealed class ShipmentOwnershipTests
{
    private const int OrderId = 1;
    private const int Assigned = 7;
    private const int Other = 8;
    private static readonly DeliveryProofUpload File = new(() => new MemoryStream([1]), "webp");

    [Fact]
    public async Task AnotherActiveShipperCannotReadStartOrDeliverTheOrder()
    {
        using var db = new ServiceDb();
        SeedOrder(db);
        var storage = new Mock<IDeliveryProofUploader>(MockBehavior.Strict);
        var service = CreateService(db, storage);

        Assert.Empty((await service.ListAssignedAsync(Other, 1, null, default)).Items);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.GetAssignedAsync(Other, OrderId, default));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.StartAsync(OrderId, Other, default));
        Assert.Equal(OrderStatus.Confirmed, db.Store.Orders.Single().OrderStatus);
        db.VerifyWrites(Times.Never());

        await service.StartAsync(OrderId, Assigned, default);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.DeliverAsync(OrderId, Other, [File], default));
        Assert.Equal(OrderStatus.Shipping, db.Store.Orders.Single().OrderStatus);
        Assert.Empty(db.Store.DeliveryProofs);
        storage.VerifyNoOtherCalls();
        db.VerifyWrites(Times.Once());
    }

    [Fact]
    public async Task DisabledAssignedShipperCannotDeliverOrUploadProof()
    {
        using var db = new ServiceDb();
        SeedOrder(db, active: false, shipping: true);
        var storage = new Mock<IDeliveryProofUploader>(MockBehavior.Strict);
        var service = CreateService(db, storage);

        await Assert.ThrowsAsync<ForbiddenException>(() => service.DeliverAsync(OrderId, Assigned, [File], default));

        Assert.Equal(OrderStatus.Shipping, db.Store.Orders.Single().OrderStatus);
        storage.VerifyNoOtherCalls();
        db.VerifyWrites(Times.Never());
    }

    [Fact]
    public async Task ActiveAssignedShipperCanDeliverAndRecordTheProofAndCodPayment()
    {
        using var db = new ServiceDb();
        SeedOrder(db, shipping: true);
        var storage = new Mock<IDeliveryProofUploader>(MockBehavior.Strict);
        storage.Setup(u => u.UploadAsync(OrderId, File, default))
            .ReturnsAsync(new UploadedDeliveryProof("https://example.test/proof.webp", "proof"));

        var (shipment, _) = await CreateService(db, storage).DeliverAsync(OrderId, Assigned, [File], default);

        Assert.Equal("Delivered", shipment.OrderStatus);
        Assert.Equal("Paid", shipment.PaymentStatus);
        Assert.NotNull(shipment.DeliveredAt);
        Assert.Equal(1, shipment.ProofCount);
        var proof = db.Store.DeliveryProofs.Single();
        Assert.Equal(Assigned, proof.ShipperId);
        Assert.Equal(OrderId, proof.OrderId);
        storage.Verify(u => u.UploadAsync(OrderId, File, default), Times.Once);
        db.VerifyWrites(Times.Once());
    }

    private static void SeedOrder(ServiceDb db, bool active = true, bool shipping = false)
    {
        var order = new Order { Id = OrderId, UserId = 17, PaymentMethod = PaymentMethod.COD };
        order.ConfirmCod();
        order.AssignShipper(Assigned);
        if (shipping) order.StartShipping();
        db.Seed(order, new User { Id = Assigned, Role = UserRole.Shipper, IsActive = active },
            new User { Id = Other, Role = UserRole.Shipper, IsActive = true });
        db.Context.Setup(c => c.LockOrderAsync(OrderId, default)).ReturnsAsync(true);
    }

    private static ShipmentService CreateService(ServiceDb db, Mock<IDeliveryProofUploader> storage)
        => new(db.Context.Object, storage.Object, NullLogger<ShipmentService>.Instance);
}
