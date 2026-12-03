using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using VoltechStore.Application.DTOs.Orders;
using VoltechStore.Domain.Entities;

namespace VoltechStore.Application.Interfaces;

public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<Category> Categories { get; }
    DbSet<Product> Products { get; }
    DbSet<ProductImage> ProductImages { get; }
    DbSet<Cart> Carts { get; }
    DbSet<CartItem> CartItems { get; }
    DbSet<Order> Orders { get; }
    DbSet<OrderDetail> OrderDetails { get; }
    DbSet<PaymentTransaction> PaymentTransactions { get; }
    DbSet<DeliveryProof> DeliveryProofs { get; }

    DatabaseFacade Database { get; }
    Task<bool> LockCartOwnerAsync(int userId, CancellationToken cancellationToken);
    Task<bool> LockOrderAsync(int orderId, CancellationToken cancellationToken);
    Task<ReservedProduct?> ReserveOrderStockAsync(int productId, int quantity, CancellationToken cancellationToken);
    Task RestoreOrderStockAsync(int productId, int quantity, CancellationToken cancellationToken);
    Task<long> NextOrderNumberAsync(CancellationToken cancellationToken);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
