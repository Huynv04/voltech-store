using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using VoltechStore.Application.Interfaces;

namespace VoltechStore.Infrastructure.Services;

public sealed class VnPayGateway(IConfiguration configuration) : IPaymentGateway
{
    private const string PaymentUrl = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html";
    private string? Merchant => configuration["VNPay:TmnCode"];
    private string? Secret => configuration["VNPay:HashSecret"];
    private string? ReturnUrl => configuration["VNPay:ReturnUrl"];

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Merchant) && !string.IsNullOrWhiteSpace(Secret) &&
        Uri.TryCreate(ReturnUrl, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || (uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttp));

    public string CreateUrl(string reference, string orderCode, decimal amount,
        DateTime createdAt, DateTime expiresAt, string ipAddress)
    {
        var query = Encode(new Dictionary<string, string>
        {
            ["vnp_Amount"] = (amount * 100).ToString("0", CultureInfo.InvariantCulture),
            ["vnp_Command"] = "pay",
            ["vnp_CreateDate"] = FormatDate(createdAt),
            ["vnp_CurrCode"] = "VND",
            ["vnp_ExpireDate"] = FormatDate(expiresAt),
            ["vnp_IpAddr"] = ipAddress,
            ["vnp_Locale"] = "vn",
            ["vnp_OrderInfo"] = $"Thanh toan don hang {orderCode}",
            ["vnp_OrderType"] = "other",
            ["vnp_ReturnUrl"] = ReturnUrl!,
            ["vnp_TmnCode"] = Merchant!,
            ["vnp_TxnRef"] = reference,
            ["vnp_Version"] = "2.1.0"
        });
        return $"{PaymentUrl}?{query}&vnp_SecureHash={Convert.ToHexString(Sign(query)).ToLowerInvariant()}";
    }

    public PaymentCallback? Verify(IReadOnlyDictionary<string, string> query)
    {
        if (!IsConfigured || !query.TryGetValue("vnp_SecureHash", out var signature) || signature.Length != 128)
            return null;

        Span<byte> received = stackalloc byte[64];
        if (Convert.FromHexString(signature, received, out _, out var written) != System.Buffers.OperationStatus.Done ||
            written != received.Length)
            return null;

        var fields = query.Where(p => p.Key.StartsWith("vnp_", StringComparison.Ordinal) &&
            p.Key is not ("vnp_SecureHash" or "vnp_SecureHashType") && p.Value.Length > 0);
        if (!CryptographicOperations.FixedTimeEquals(Sign(Encode(fields)), received) ||
            query.GetValueOrDefault("vnp_TmnCode") != Merchant)
            return null;

        var reference = query.GetValueOrDefault("vnp_TxnRef");
        var code = query.GetValueOrDefault("vnp_ResponseCode");
        var status = query.GetValueOrDefault("vnp_TransactionStatus");
        if (string.IsNullOrEmpty(reference) || reference.Length > 64 || code?.Length != 2 || status?.Length != 2 ||
            !long.TryParse(query.GetValueOrDefault("vnp_Amount"), NumberStyles.None, CultureInfo.InvariantCulture, out var amount))
            return null;

        return new PaymentCallback(reference, amount, code, status,
            Limited(query, "vnp_TransactionNo", 64), Limited(query, "vnp_BankCode", 32), Limited(query, "vnp_PayDate", 20));
    }

    private static string? Limited(IReadOnlyDictionary<string, string> query, string key, int max)
        => query.GetValueOrDefault(key) is { Length: > 0 } value && value.Length <= max ? value : null;

    private byte[] Sign(string query)
        => HMACSHA512.HashData(Encoding.UTF8.GetBytes(Secret!), Encoding.UTF8.GetBytes(query));

    private static string Encode(IEnumerable<KeyValuePair<string, string>> fields)
        => string.Join("&", fields.OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => $"{WebUtility.UrlEncode(p.Key)}={WebUtility.UrlEncode(p.Value)}"));

    private static string FormatDate(DateTime utc)
        => utc.AddHours(7).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
}
