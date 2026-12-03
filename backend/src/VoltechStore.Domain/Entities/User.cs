using VoltechStore.Domain.Enums;

namespace VoltechStore.Domain.Entities;

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Customer;
    public string? AvatarUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public string? RefreshToken { get; set; }
    public DateTime? RefreshTokenExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Cart? Cart { get; set; }

    // Bắt buộc tách 2 collection vì Order có 2 khóa ngoại cùng trỏ về Users (UserId & ShipperId)
    public ICollection<Order> CustomerOrders { get; set; } = [];
    public ICollection<Order> AssignedOrders { get; set; } = [];
    public ICollection<DeliveryProof> UploadedProofs { get; set; } = [];
}