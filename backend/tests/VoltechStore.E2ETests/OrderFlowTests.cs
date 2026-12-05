using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VoltechStore.Application.DTOs.Orders;
using VoltechStore.Infrastructure.Persistence;

namespace VoltechStore.E2ETests;

public sealed class OrderFlowTests(OrderFixture factory) : IClassFixture<OrderFixture>
{
    private static readonly byte[] SamplePng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jR1sAAAAASUVORK5CYII=");

    [Fact]
    public async Task VnPaySuccessThenShipperDeliversAndCustomerCompletes()
    {
        using var client = OpenClient();
        var (admin, customer, product) = await PrepareAsync(client);
        var order = await CheckoutAsync(client, customer, product, "VNPay");
        var attempt = await PaymentLinkAsync(client, order.Id, customer);
        await SendProviderResultAsync(client, order, attempt, succeeded: true);
        var paid = await ReadOrderAsync(client, order.Id, customer);
        Assert.Equal("Confirmed", paid.OrderStatus);
        Assert.Equal("Paid", paid.PaymentStatus);
        await DeliverAsync(client, admin, paid.Id);
        await SendAsync(client, HttpMethod.Patch, $"api/orders/{order.Id}/complete", HttpStatusCode.OK, customer);
        var completed = await ReadOrderAsync(client, order.Id, customer);
        Assert.Equal("Completed", completed.OrderStatus);
        Assert.Equal("Paid", completed.PaymentStatus);
        var dashboard = await SendAsync(client, HttpMethod.Get, "api/admin/dashboard", HttpStatusCode.OK, admin);
        Assert.True(dashboard.GetProperty("totalRevenue").GetDecimal() >= paid.TotalAmount);
        Assert.Equal(12, dashboard.GetProperty("monthlyRevenue").GetArrayLength());
        Assert.InRange(dashboard.GetProperty("bestSellingProducts").GetArrayLength(), 1, 5);
        var year = dashboard.GetProperty("revenueYear").GetInt32();
        var historical = await SendAsync(client, HttpMethod.Get, $"api/admin/dashboard?year={year - 2}",
            HttpStatusCode.OK, admin);
        Assert.Equal(year - 2, historical.GetProperty("revenueYear").GetInt32());
        Assert.Equal(12, historical.GetProperty("monthlyRevenue").GetArrayLength());
        Assert.Contains(historical.GetProperty("revenueYears").EnumerateArray(), entry => entry.GetInt32() == year);
        var matching = await SendAsync(client, HttpMethod.Get,
            $"api/admin/orders?search={order.OrderCode}&status=Completed&paymentMethod=VNPay&paymentStatus=Paid",
            HttpStatusCode.OK, admin);
        Assert.Equal(order.Id, Assert.Single(matching.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt32());
        await SendAsync(client, HttpMethod.Patch, $"api/products/{product}/visibility",
            HttpStatusCode.NoContent, admin, new { isActive = false });
        var hidden = await SendAsync(client, HttpMethod.Get, $"api/products/admin/{product}", HttpStatusCode.OK, admin);
        Assert.False(hidden.GetProperty("isActive").GetBoolean());
        Assert.Equal(150_000, hidden.GetProperty("price").GetDecimal());
    }

    [Fact]
    public async Task CodBecomesPaidWhenShipperUploadsDeliveryProof()
    {
        using var client = OpenClient();
        var (admin, customer, product) = await PrepareAsync(client);
        var order = await CheckoutAsync(client, customer, product, "COD");
        Assert.Equal("Unpaid", order.PaymentStatus);
        await SendAsync(client, HttpMethod.Patch, $"api/orders/{order.Id}/confirm", HttpStatusCode.OK, admin);
        await DeliverAsync(client, admin, order.Id);
        var delivered = await ReadOrderAsync(client, order.Id, customer);
        Assert.Equal("Delivered", delivered.OrderStatus);
        Assert.Equal("Paid", delivered.PaymentStatus);
    }

    [Fact]
    public async Task VnPayFailureCanRetryWithANewReference()
    {
        using var client = OpenClient();
        var (_, customer, product) = await PrepareAsync(client);
        var order = await CheckoutAsync(client, customer, product, "VNPay");
        var first = await PaymentLinkAsync(client, order.Id, customer);
        await SendProviderResultAsync(client, order, first, succeeded: false);
        var failed = await ReadOrderAsync(client, order.Id, customer);
        Assert.Equal("Pending", failed.OrderStatus);
        Assert.Equal("Failed", failed.PaymentStatus);

        var retry = await PaymentLinkAsync(client, order.Id, customer);
        Assert.NotEqual(first, retry);
        await SendProviderResultAsync(client, order, retry, succeeded: true);
        var paid = await ReadOrderAsync(client, order.Id, customer);
        Assert.Equal("Confirmed", paid.OrderStatus);
        Assert.Equal("Paid", paid.PaymentStatus);
    }

    [Fact]
    public async Task ExpirationWorkerCancelsOverdueVnPayOrderAndRestoresStock()
    {
        using var client = OpenClient();
        var (_, customer, product) = await PrepareAsync(client);
        var order = await CheckoutAsync(client, customer, product, "VNPay");
        Assert.Equal(order.CreatedAt.AddMinutes(15), order.ExpiresAt);
        Assert.Equal(2, await ReadStockAsync(client, product));

        // Advance this fixture beyond the 15-minute payment window plus the 2-minute grace period.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var elapsed = DateTime.UtcNow.AddMinutes(-18);
            await db.Orders.Where(row => row.Id == order.Id).ExecuteUpdateAsync(update => update
                .SetProperty(row => row.CreatedAt, elapsed).SetProperty(row => row.ExpiresAt, elapsed.AddMinutes(15)));
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(80));
        while ((await ReadOrderAsync(client, order.Id, customer)).OrderStatus != "Cancelled")
            await Task.Delay(TimeSpan.FromSeconds(1), timeout.Token);
        Assert.Equal(3, await ReadStockAsync(client, product));
    }

    [Fact]
    public async Task AdminLowStockFilterIncludesOnlyOneThroughFive()
    {
        using var client = OpenClient();
        var admin = (await SignInAsync(client, "admin@volttech.vn", "Admin@123")).GetProperty("accessToken").GetString()!;
        var categories = await SendAsync(client, HttpMethod.Get, "api/categories", HttpStatusCode.OK);
        var categoryId = categories.EnumerateArray().First().GetProperty("id").GetInt32();
        var term = Guid.NewGuid().ToString("N");

        foreach (var stock in new[] { 0, 1, 5, 6, 200 })
        {
            await SendAsync(client, HttpMethod.Post, "api/products", HttpStatusCode.Created, admin, new
            {
                categoryId, name = $"Stock test {term} {stock}", sku = $"STOCK-{term.ToUpperInvariant()}-{stock}",
                price = 100_000, stockQuantity = stock, isActive = true
            });
        }

        var result = await SendAsync(client, HttpMethod.Get,
            $"api/products/admin?categoryId={categoryId}&searchTerm={term}&inStock=true&maxStock=5",
            HttpStatusCode.OK, admin);
        var quantities = result.GetProperty("items").EnumerateArray()
            .Select(product => product.GetProperty("stockQuantity").GetInt32()).Order().ToArray();

        Assert.Equal(2, result.GetProperty("totalCount").GetInt32());
        Assert.Equal(new[] { 1, 5 }, quantities);
    }

    private HttpClient OpenClient() => factory.CreateClient(new() { BaseAddress = new("https://localhost/") });

    private static async Task<(string Admin, string Customer, int Product)> PrepareAsync(HttpClient client)
    {
        var admin = (await SignInAsync(client, "admin@volttech.vn", "Admin@123")).GetProperty("accessToken").GetString()!;
        var key = Guid.NewGuid().ToString("N");
        var account = await SendAsync(client, HttpMethod.Post, "api/auth/register", HttpStatusCode.Created, body: new
        {
            email = $"e2e-{key}@example.test", password = $"Fixture-{key}", confirmPassword = $"Fixture-{key}",
            fullName = "E2E Customer", phoneNumber = "0900000000"
        });
        var categories = await SendAsync(client, HttpMethod.Get, "api/categories", HttpStatusCode.OK);
        var categoryId = categories.EnumerateArray().First().GetProperty("id").GetInt32();
        var product = await SendAsync(client, HttpMethod.Post, "api/products", HttpStatusCode.Created, admin, new
        {
            categoryId, name = $"E2E product {key}", sku = $"E2E-{key.ToUpperInvariant()}",
            price = 150_000, stockQuantity = 3, isActive = true
        });
        return (admin, account.GetProperty("accessToken").GetString()!, product.GetProperty("id").GetInt32());
    }

    private static Task<JsonElement> SignInAsync(HttpClient client, string email, string password)
        => SendAsync(client, HttpMethod.Post, "api/auth/login", HttpStatusCode.OK, body: new { email, password });

    private static async Task<OrderDto> CheckoutAsync(HttpClient client, string customer, int product, string paymentMethod)
    {
        await SendAsync(client, HttpMethod.Post, "api/cart/items", HttpStatusCode.OK, customer,
            new { productId = product, quantity = 1 });
        var data = await SendAsync(client, HttpMethod.Post, "api/orders", HttpStatusCode.Created, customer, new
        {
            receiverName = "E2E Customer", receiverPhone = "0900000000",
            shippingAddress = "Example street, test city", paymentMethod
        });
        return data.Deserialize<OrderDto>(JsonSerializerOptions.Web)!;
    }

    private static async Task<OrderDto> ReadOrderAsync(HttpClient client, int id, string customer)
        => (await SendAsync(client, HttpMethod.Get, $"api/orders/{id}", HttpStatusCode.OK, customer))
            .Deserialize<OrderDto>(JsonSerializerOptions.Web)!;

    private static async Task<int> ReadStockAsync(HttpClient client, int id)
        => (await SendAsync(client, HttpMethod.Get, $"api/products/{id}", HttpStatusCode.OK))
            .GetProperty("stockQuantity").GetInt32();

    private static async Task<string> PaymentLinkAsync(HttpClient client, int id, string customer)
    {
        var data = await SendAsync(client, HttpMethod.Post, $"api/payments/vnpay/repay/{id}", HttpStatusCode.OK, customer);
        var uri = new Uri(data.GetProperty("paymentUrl").GetString()!);
        Assert.Equal("sandbox.vnpayment.vn", uri.Host);
        return QueryHelpers.ParseQuery(uri.Query)["vnp_TxnRef"].ToString();
    }

    private static async Task SendProviderResultAsync(HttpClient client, OrderDto order, string reference, bool succeeded)
    {
        var fields = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Amount"] = ((long)(order.TotalAmount * 100)).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["vnp_ResponseCode"] = succeeded ? "00" : "24", ["vnp_TransactionStatus"] = succeeded ? "00" : "02",
            ["vnp_TmnCode"] = OrderFixture.TestMerchant, ["vnp_TxnRef"] = reference
        };
        using var encoded = new FormUrlEncodedContent(fields);
        var query = await encoded.ReadAsStringAsync();
        var signature = HMACSHA512.HashData(Encoding.UTF8.GetBytes(OrderFixture.TestHashSecret), Encoding.UTF8.GetBytes(query));
        var response = await SendAsync(client, HttpMethod.Get,
            $"api/payments/vnpay/ipn?{query}&vnp_SecureHash={Convert.ToHexString(signature)}", HttpStatusCode.OK);
        Assert.Equal("00", response.GetProperty("RspCode").GetString());
    }

    private static async Task DeliverAsync(HttpClient client, string admin, int id)
    {
        var shipper = await SignInAsync(client, "shipper@volttech.vn", "Shipper@123");
        var shipperId = shipper.GetProperty("user").GetProperty("id").GetInt32();
        var token = shipper.GetProperty("accessToken").GetString()!;
        await SendAsync(client, HttpMethod.Patch, $"api/orders/{id}/assign-shipper", HttpStatusCode.OK, admin, new { shipperId });
        await SendAsync(client, HttpMethod.Patch, $"api/orders/{id}/start-shipping", HttpStatusCode.OK, token);

        using var form = new MultipartFormDataContent();
        using var image = new ByteArrayContent(SamplePng);
        image.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(image, "files", "proof.png");
        var proof = await SendAsync(client, HttpMethod.Patch, $"api/orders/{id}/delivered", HttpStatusCode.OK, token, content: form);
        Assert.Equal(1, proof.GetProperty("proofCount").GetInt32());
    }

    private static async Task<JsonElement> SendAsync(HttpClient client, HttpMethod method, string path,
        HttpStatusCode expected, string? token = null, object? body = null, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = content ?? (body is null ? null : JsonContent.Create(body));
        using var response = await client.SendAsync(request);
        var result = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected,
            $"{method} {path.Split('?')[0]} expected {(int)expected}, got {(int)response.StatusCode}: {result}");
        return response.StatusCode == HttpStatusCode.NoContent ? default : JsonSerializer.Deserialize<JsonElement>(result);
    }
}
