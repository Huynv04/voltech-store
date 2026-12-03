// Persistence/Configurations/OrderConfiguration.cs
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoltechStore.Domain.Entities;
using VoltechStore.Domain.Enums;

namespace VoltechStore.Infrastructure.Persistence.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders", t =>
        {
            t.HasCheckConstraint("ck_orders_order_status",
                "order_status IN ('Pending', 'Confirmed', 'Shipping', 'Delivered', 'Completed', 'Cancelled')");
            t.HasCheckConstraint("ck_orders_payment_status",
                "payment_status IN ('Unpaid', 'Paid', 'Failed', 'Refunded')");
            t.HasCheckConstraint("ck_orders_payment_method",
                "payment_method IN ('COD', 'VNPay')");
            t.HasCheckConstraint("ck_orders_total_amount", "total_amount >= 0");
        });

        builder.HasKey(o => o.Id);

        builder.Property(o => o.OrderCode).IsRequired().HasMaxLength(32);
        builder.Property(o => o.OrderStatus)
            .IsRequired()
            .HasMaxLength(20)
            .HasConversion<string>()
            .HasDefaultValue(OrderStatus.Pending);

        builder.Property(o => o.PaymentStatus)
            .IsRequired()
            .HasMaxLength(20)
            .HasConversion<string>()
            .HasDefaultValue(PaymentStatus.Unpaid);

        builder.Property(o => o.PaymentMethod)
            .IsRequired()
            .HasMaxLength(20)
            .HasConversion<string>();

        builder.Property(o => o.TotalAmount).HasPrecision(18, 2);
        builder.Property(o => o.ReceiverName).IsRequired().HasMaxLength(150);
        builder.Property(o => o.ReceiverPhone).IsRequired().HasMaxLength(20);
        builder.Property(o => o.ShippingAddress).IsRequired();
        builder.Property(o => o.OrderNote).HasMaxLength(500);

        // Tách tường minh 2 khóa ngoại cùng trỏ về bảng Users
        builder.HasOne(o => o.Customer)
            .WithMany(u => u.CustomerOrders)
            .HasForeignKey(o => o.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(o => o.Shipper)
            .WithMany(u => u.AssignedOrders)
            .HasForeignKey(o => o.ShipperId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(o => o.OrderCode).IsUnique();

        // Lịch sử đơn hàng của khách (mới nhất lên đầu)
        builder.HasIndex(o => new { o.UserId, o.CreatedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_orders_user_created");

        // Danh sách đơn được gán cho Shipper
        builder.HasIndex(o => new { o.ShipperId, o.OrderStatus })
            .HasDatabaseName("ix_orders_shipper_status")
            .HasFilter("shipper_id IS NOT NULL");

        // Background Worker 1: Quét đơn VNPay quá hạn (BR-01)
        builder.HasIndex(o => o.ExpiresAt)
            .HasDatabaseName("ix_orders_vnpay_expiration")
            .HasFilter("order_status = 'Pending' AND payment_method = 'VNPay' AND payment_status <> 'Paid'");

        // Background Worker 2: Quét đơn Delivered quá 3 ngày (BR-06)
        builder.HasIndex(o => o.DeliveredAt)
            .HasDatabaseName("ix_orders_delivered_autocomplete")
            .HasFilter("order_status = 'Delivered'");

        // Thống kê doanh thu trên Admin Dashboard
        builder.HasIndex(o => new { o.CreatedAt, o.PaymentStatus })
            .HasDatabaseName("ix_orders_analytics_revenue")
            .HasFilter("payment_status = 'Paid'");
    }
}