// Entities/Product.cs
namespace VoltechStore.Domain.Entities;

public class Product
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal? DiscountPrice { get; set; }
    public int StockQuantity { get; set; }
    public bool IsDeleted { get; set; }
    public bool IsActive { get; set; } = true;
    public string Description { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Ánh xạ vào cột hệ thống xmin của PostgreSQL để chống xung đột cập nhật (Optimistic Concurrency)
    public uint Version { get; set; }

    // Computed property dùng khi tính Price Snapshot (không lưu xuống DB)
    public decimal EffectivePrice => DiscountPrice ?? Price;

    // Navigation properties
    public Category Category { get; set; } = null!;
    public ICollection<ProductImage> Images { get; set; } = [];
}