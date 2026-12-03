// Entities/DeliveryProof.cs
namespace VoltechStore.Domain.Entities;

public class DeliveryProof
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ShipperId { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public Order Order { get; set; } = null!;
    public User Shipper { get; set; } = null!;
}