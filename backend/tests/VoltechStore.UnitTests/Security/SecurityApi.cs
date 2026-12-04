using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using VoltechStore.Api.Workers;
using VoltechStore.Application.Interfaces;
using Microsoft.Extensions.Hosting;

namespace VoltechStore.UnitTests.Security;

public sealed class SecurityApi : WebApplicationFactory<Program>
{
    internal Mock<IAppDbContext> Database { get; } = new(MockBehavior.Strict);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("SecurityTests")
            .UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Database=unused_security_test")
            .UseSetting("JwtSettings:Issuer", "security-tests")
            .UseSetting("JwtSettings:Audience", "security-tests")
            .UseSetting("JwtSettings:SecretKey", "security-tests-only-jwt-fixture-key-0000000000000000")
            .UseSetting("VNPay:TmnCode", "UNITTEST")
            .UseSetting("VNPay:HashSecret", "security-tests-only-payment-fixture")
            .UseSetting("VNPay:ReturnUrl", "https://example.test/payment/return")
            .ConfigureServices(services =>
            {
                services.RemoveAll<IAppDbContext>();
                services.AddSingleton(Database.Object);
                var workers = services.Where(service => service.ServiceType == typeof(IHostedService) &&
                    (service.ImplementationType == typeof(OrderExpirationService) ||
                     service.ImplementationType == typeof(AutoCompleteService))).ToArray();
                foreach (var worker in workers) services.Remove(worker);
            });
    }
}
