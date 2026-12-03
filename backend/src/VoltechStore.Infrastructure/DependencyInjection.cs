using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VoltechStore.Application.Interfaces;
using VoltechStore.Infrastructure.Persistence;
using VoltechStore.Infrastructure.Services;
using VoltechStore.Infrastructure.Settings;

namespace VoltechStore.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // 1. Database (PostgreSQL + SnakeCase)
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IPaymentGateway, VnPayGateway>();
        services.AddScoped<IProductTextSearch, PostgresProductTextSearch>();

        // 2. JWT settings (validate ở AddJwtAuthentication trong Api)
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));

        // 3. Auth services
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<CloudinaryImageUploader>();
        services.AddScoped<IAvatarUploader>(sp => sp.GetRequiredService<CloudinaryImageUploader>());
        services.AddScoped<IProductImageUploader>(sp => sp.GetRequiredService<CloudinaryImageUploader>());
        services.AddScoped<IDeliveryProofUploader>(sp => sp.GetRequiredService<CloudinaryImageUploader>());
        services.AddScoped<IDeliveryProofAccess>(sp => sp.GetRequiredService<CloudinaryImageUploader>());

        return services;
    }
}
