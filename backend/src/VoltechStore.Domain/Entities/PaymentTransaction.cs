// Entities/PaymentTransaction.cs
namespace VoltechStore.Domain.Entities;

public class PaymentTransaction
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string TxnRef { get; set; } = string.Empty;
    public string? VnpTransactionNo { get; set; }
    public decimal Amount { get; set; }
    public string? BankCode { get; set; }
    public string? PayDate { get; set; }
    public string? ResponseCode { get; set; }
    public bool IsProcessed { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Order Order { get; set; } = null!;
}