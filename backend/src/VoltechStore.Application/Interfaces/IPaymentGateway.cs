namespace VoltechStore.Application.Interfaces;

public interface IPaymentGateway
{
    bool IsConfigured { get; }
    string CreateUrl(string reference, string orderCode, decimal amount, DateTime createdAt, DateTime expiresAt, string ipAddress);
    PaymentCallback? Verify(IReadOnlyDictionary<string, string> query);
}

public sealed record PaymentCallback(
    string Reference, long AmountInMinorUnits, string ResponseCode, string TransactionStatus,
    string? ProviderTransactionNo, string? BankCode, string? PayDate)
{
    public bool Succeeded => ResponseCode == "00" && TransactionStatus == "00";
}
