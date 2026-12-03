// Persistence/Configurations/OrderDetailConfiguration.cs
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoltechStore.Domain.Entities;

namespace VoltechStore.Infrastructure.Persistence.Configurations;

public class OrderDetailConfiguration : IEntityTypeConfiguration<OrderDetail>
{
    public void Configure(EntityTypeBuilder<OrderDetail> builder)
    {
        builder.ToTable("order_details", t =>
        {
            t.HasCheckConstraint("ck_order_details_price", "unit_price_at_purchase >= 0");
            t.HasCheckConstraint("ck_order_details_quantity", "quantity > 0");
        });

        builder.HasKey(od => od.Id);

        builder.Property(od => od.ProductNameSnapshot).IsRequired().HasMaxLength(200);
        builder.Property(od => od.UnitPriceAtPurchase).HasPrecision(18, 2);

        builder.HasOne(od => od.Order)
            .WithMany(o => o.Details)
            .HasForeignKey(od => od.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(od => od.Product)
            .WithMany()
            .HasForeignKey(od => od.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}