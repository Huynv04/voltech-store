// Entities/OrderDetail.cs
namespace VoltechStore.Domain.Entities;

public class OrderDetail
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ProductId { get; set; }

    // BR-02: Price Snapshot & tên sản phẩm tại thời điểm đặt hàng
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public decimal UnitPriceAtPurchase { get; set; }
    public int Quantity { get; set; }

    public Order Order { get; set; } = null!;
    public Product Product { get; set; } = null!;
}