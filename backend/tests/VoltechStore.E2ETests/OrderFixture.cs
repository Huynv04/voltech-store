using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using VoltechStore.Application.Interfaces;

namespace VoltechStore.E2ETests;

public sealed class OrderFixture : WebApplicationFactory<Program>
{
    internal const string TestMerchant = "E2ETEST1";
    internal const string TestHashSecret = "voltech-e2e-inprocess-fixture-only";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connection = new NpgsqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable("E2E_CONNECTION") ?? throw new InvalidOperationException("Set E2E_CONNECTION."));
        if (connection.Database != "voltech_store_e2e" || connection.Host is not ("localhost" or "127.0.0.1"))
            throw new InvalidOperationException("E2E requires a local, isolated voltech_store_e2e database.");

        builder.UseEnvironment("E2E")
            .UseSetting("ConnectionStrings:DefaultConnection", connection.ConnectionString)
            .UseSetting("Database:InitializeOnStartup", "true")
            .UseSetting("SeedData:Mode", "Demo")
            .UseSetting("JwtSettings:SecretKey", "voltech-e2e-inprocess-fixture-only-0123456789")
            .UseSetting("JwtSettings:Issuer", "voltech-e2e")
            .UseSetting("JwtSettings:Audience", "voltech-e2e")
            .UseSetting("VNPay:TmnCode", TestMerchant)
            .UseSetting("VNPay:HashSecret", TestHashSecret)
            .UseSetting("VNPay:ReturnUrl", "https://example.test/payment/vnpay/return")
            .ConfigureServices(services =>
            {
                services.RemoveAll<IDeliveryProofUploader>();
                services.AddSingleton<IDeliveryProofUploader>(new LocalProofStore());
            });
    }

    private sealed class LocalProofStore : IDeliveryProofUploader
    {
        public async Task<UploadedDeliveryProof> UploadAsync(int orderId, DeliveryProofUpload file, CancellationToken ct)
        {
            await using var stream = file.OpenReadStream();
            await stream.CopyToAsync(Stream.Null, ct);
            var id = $"e2e-{orderId}-{Guid.NewGuid():N}";
            return new($"https://example.test/{id}.webp", id);
        }

        public Task DeleteAsync(UploadedDeliveryProof image, CancellationToken ct) => Task.CompletedTask;
    }
}
