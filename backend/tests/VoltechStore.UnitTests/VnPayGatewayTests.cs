using Microsoft.Extensions.Configuration;
using VoltechStore.Application.Interfaces;
using VoltechStore.Infrastructure.Services;

namespace VoltechStore.UnitTests;

public sealed class VnPayGatewayTests
{
    // Fixed HMAC-SHA512 vectors computed independently over the URL-encoded query strings.
    private const string CallbackSignature = "a8fc599635a857769708e8b1fb1d2c53539a3d29941e7b95eb90945b4440cea716aa5af08d3cf18ac01e25a0d287ada0ddbf650fe6da3b5b9701308fb3dd8ce8";
    private const string LinkSignature = "786a00aa8117c9a2ed7f8a955ad3ffdb4aac0fc71be8804f04de4a7e0064e55232ecc40c86c345c5e1b91e975a98bd0109a884752194895cec97fb578ae8251a";

    [Fact]
    public void CallbackVerifiesKnownSignatureWithOutOfOrderFieldsAndEncodedText()
    {
        var callback = Assert.IsType<PaymentCallback>(Gateway().Verify(SignedCallback()));
        Assert.Equal("attempt-1", callback.Reference);
        Assert.Equal(17_500_000L, callback.AmountInMinorUnits);
        Assert.True(callback.Succeeded);
    }

    [Theory]
    [InlineData("vnp_Amount", "17500001")]
    [InlineData("vnp_TxnRef", "another-attempt")]
    [InlineData("vnp_TmnCode", "OTHER")]
    [InlineData("vnp_SecureHash", "too-short")]
    public void CallbackRejectsChangedFieldsOrMalformedSignature(string field, string value)
    {
        var query = SignedCallback();
        query[field] = value;
        Assert.Null(Gateway().Verify(query));
    }

    [Fact]
    public void CreateUrlSignsAmountsAndPeriodInVietnamLocalTime()
    {
        var created = new DateTime(2026, 12, 4, 8, 0, 0, DateTimeKind.Utc);
        var url = Gateway().CreateUrl("attempt-1", "ORD-7", 175_000m, created, created.AddMinutes(15), "127.0.0.1");

        Assert.Contains("vnp_Amount=17500000&", url);
        Assert.Contains("vnp_CreateDate=20261204150000&", url);
        Assert.Contains("vnp_ExpireDate=20261204151500&", url);
        Assert.EndsWith($"&vnp_SecureHash={LinkSignature}", url);
    }

    private static VnPayGateway Gateway() => new(new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?>
        {
            ["VNPay:TmnCode"] = "UNITTEST", ["VNPay:HashSecret"] = "test-only-secret",
            ["VNPay:ReturnUrl"] = "https://store.example/return"
        }).Build());

    private static Dictionary<string, string> SignedCallback() => new()
    {
        ["vnp_TxnRef"] = "attempt-1", ["vnp_ResponseCode"] = "00", ["vnp_TransactionStatus"] = "00",
        ["vnp_Amount"] = "17500000", ["vnp_OrderInfo"] = "Giao hàng & COD", ["vnp_TmnCode"] = "UNITTEST",
        ["vnp_SecureHash"] = CallbackSignature, ["vnp_SecureHashType"] = "HMACSHA512", ["campaign"] = "ignored"
    };
}
