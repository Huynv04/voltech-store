using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using VoltechStore.Application.Interfaces;
using VoltechStore.Infrastructure.Persistence;

namespace VoltechStore.UnitTests;

internal sealed class ServiceDb : IDisposable
{
    public AppDbContext Store { get; } = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    public Mock<IAppDbContext> Context { get; } = new(MockBehavior.Strict);
    public Mock<IDbContextTransaction> Transaction { get; } = new();

    public ServiceDb()
    {
        var database = new Mock<DatabaseFacade>(Store);
        database.Setup(db => db.BeginTransactionAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Transaction.Object);
        Context.SetupGet(db => db.Database).Returns(database.Object);
        Context.SetupGet(db => db.Orders).Returns(Store.Orders);
        Context.SetupGet(db => db.Carts).Returns(Store.Carts);
        Context.SetupGet(db => db.CartItems).Returns(Store.CartItems);
        Context.SetupGet(db => db.Products).Returns(Store.Products);
        Context.SetupGet(db => db.PaymentTransactions).Returns(Store.PaymentTransactions);
        Context.SetupGet(db => db.Users).Returns(Store.Users);
        Context.SetupGet(db => db.DeliveryProofs).Returns(Store.DeliveryProofs);
        Context.Setup(db => db.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns((CancellationToken ct) => Store.SaveChangesAsync(ct));
    }

    public void Seed(params object[] entities)
    {
        Store.AddRange(entities);
        Store.SaveChanges();
        Store.ChangeTracker.Clear();
    }

    public void VerifyWrites(Times times)
    {
        Context.Verify(db => db.SaveChangesAsync(It.IsAny<CancellationToken>()), times);
        Transaction.Verify(tx => tx.CommitAsync(It.IsAny<CancellationToken>()), times);
    }

    public void Dispose() => Store.Dispose();
}
