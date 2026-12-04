using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using VoltechStore.Application.Interfaces;
using VoltechStore.Application.Services;
using VoltechStore.Application.Services.Auth;
using VoltechStore.Application.Services.Catalog;
namespace VoltechStore.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Tự động quét và đăng ký toàn bộ các class kế thừa AbstractValidator<T>
        // trong project VoltechStore.Application (dùng gói FluentValidation đã cài sẵn)
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        // Các Application Services (như IAuthService -> AuthService)
        // sẽ được đăng ký tại đây ở các bước tiếp theo
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<UserProfileService>();
        services.AddScoped<CategoryService>();
        services.AddScoped<ProductService>();
        services.AddScoped<CartService>();
        services.AddScoped<OrderService>();
        services.AddScoped<VnPayService>();
        services.AddScoped<AdminReadService>();
        services.AddScoped<DeliveryProofService>();
        services.AddScoped<ShipmentService>();
        return services;
    }
}
