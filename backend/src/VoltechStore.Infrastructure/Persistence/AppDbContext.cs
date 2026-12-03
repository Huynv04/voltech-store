using System.Reflection;
using Microsoft.EntityFrameworkCore;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Entities;

namespace VoltechStore.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options), IAppDbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderDetail> OrderDetails => Set<OrderDetail>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<DeliveryProof> DeliveryProofs => Set<DeliveryProof>();

    public async Task<bool> LockCartOwnerAsync(int userId, CancellationToken cancellationToken)
    {
        if (Database.CurrentTransaction is null)
            throw new InvalidOperationException("Cart owner lock requires an open transaction.");

        var users = await Database.SqlQuery<int>(
                $"SELECT id FROM users WHERE id = {userId} FOR NO KEY UPDATE")
            .ToListAsync(cancellationToken);
        return users.Count > 0;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Kích hoạt extension pg_trgm cho tìm kiếm full-text tốc độ cao
        modelBuilder.HasPostgresExtension("pg_trgm");

        // Tạo Sequence an toàn đồng thời để sinh mã đơn hàng (EC-03)
        modelBuilder.HasSequence<long>("order_code_seq")
            .StartsAt(1)
            .IncrementsBy(1);

        // Tự động quét và nạp toàn bộ 10 file IEntityTypeConfiguration<T> trong assembly này
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }
}
