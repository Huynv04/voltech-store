// Persistence/Configurations/ProductConfiguration.cs
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoltechStore.Application.Services.Catalog;
using VoltechStore.Domain.Entities;

namespace VoltechStore.Infrastructure.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products", t =>
        {
            t.HasCheckConstraint("ck_products_price", "price >= 1000");
            t.HasCheckConstraint("ck_products_discount", "discount_price IS NULL OR (discount_price > 0 AND discount_price < price)");
            t.HasCheckConstraint("ck_products_stock", "stock_quantity >= 0");
        });

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Slug).IsRequired().HasMaxLength(220);
        builder.Property(p => p.Sku).IsRequired().HasMaxLength(64);
        builder.Property(p => p.Price).HasPrecision(18, 2);
        builder.Property(p => p.DiscountPrice).HasPrecision(18, 2);
        builder.Property(p => p.StockQuantity).HasDefaultValue(0);
        builder.Property(p => p.IsDeleted).HasDefaultValue(false);
        builder.Property(p => p.IsActive).HasDefaultValue(true);
        builder.Property(p => p.Description).IsRequired().HasDefaultValue(string.Empty);
        builder.Property(p => p.ImageUrl).IsRequired().HasMaxLength(500);

        // Không lưu computed property xuống DB
        builder.Ignore(p => p.EffectivePrice);
        builder.Property<decimal>(ProductService.CatalogPriceProperty)
            .HasPrecision(18, 2)
            .HasComputedColumnSql("COALESCE(discount_price, price)", stored: true);

        // Ánh xạ vào cột hệ thống xmin của PostgreSQL (Optimistic Concurrency)
        builder.Property(p => p.Version).IsRowVersion();

        // BR-08: Global Query Filter tự động ẩn sản phẩm đã xóa mềm
        builder.HasQueryFilter(p => !p.IsDeleted);

        // BR-08: Chặn xóa Category nếu còn Product
        builder.HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.Slug).IsUnique();

        // 1. Partial Unique Index cho SKU (cho phép tạo lại SKU sau khi xóa mềm)
        builder.HasIndex(p => p.Sku)
            .IsUnique()
            .HasDatabaseName("ix_products_sku_active")
            .HasFilter("is_deleted = false");

        // 2. Composite Partial Index cho bộ lọc đa tiêu chí (KPI < 200ms)
        builder.HasIndex(nameof(Product.CategoryId), ProductService.CatalogPriceProperty)
            .HasDatabaseName("ix_products_catalog_filter")
            .HasFilter("is_deleted = false AND is_active = true");

        // 3. GIN Trigram Index cho tìm kiếm ILIKE '%keyword%' trên 100k+ dòng
        builder.HasIndex(p => p.Name)
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops")
            .HasDatabaseName("ix_products_name_trgm")
            .HasFilter("is_deleted = false");

        builder.HasIndex(p => p.Sku, "ProductSkuTrigram")
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops")
            .HasDatabaseName("ix_products_sku_trgm")
            .HasFilter("is_deleted = false");
    }
}
