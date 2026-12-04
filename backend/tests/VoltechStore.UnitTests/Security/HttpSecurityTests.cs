using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace VoltechStore.UnitTests.Security;

public sealed class HttpSecurityTests(SecurityApi api) : IClassFixture<SecurityApi>
{
    [Theory]
    [InlineData("http://localhost:4200", true)]
    [InlineData("https://untrusted.example.test", false)]
    [InlineData("http://localhost:4201", false)]
    public async Task CorsGrantsCredentialedCheckoutPreflightOnlyToTheConfiguredOrigin(string origin, bool allowed)
    {
        using var client = api.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "https://localhost/api/orders");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        if (allowed)
        {
            Assert.Equal(origin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
            Assert.Equal("true", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials")));
            Assert.Contains("POST", response.Headers.GetValues("Access-Control-Allow-Methods"));
            var headers = string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers"));
            Assert.Contains("authorization", headers, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("content-type", headers, StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
            Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(128)]
    public async Task IpnRejectsUnverifiedNotificationsBeforeDatabaseAccess(int signatureLength)
    {
        using var client = api.CreateClient();
        var path = "https://localhost/api/payments/vnpay/ipn?vnp_TmnCode=UNITTEST&vnp_TxnRef=security-fixture" +
            "&vnp_Amount=10000000&vnp_ResponseCode=00&vnp_TransactionStatus=00";
        if (signatureLength > 0) path += $"&vnp_SecureHash={new string('0', signatureLength)}";

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("97", body.GetProperty("RspCode").GetString());
        api.Database.VerifyNoOtherCalls();
    }
}
