using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using VoltechStore.Api.Extensions;
using VoltechStore.Api.Hubs;
using VoltechStore.Api.Middlewares;
using VoltechStore.Api.Workers;
using VoltechStore.Application;
using VoltechStore.Infrastructure;
using VoltechStore.Infrastructure.Persistence;
using VoltechStore.Infrastructure.Persistence.Seeders;

var builder = WebApplication.CreateBuilder(args);

// Services
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplication();
builder.Services.AddHostedService<OrderExpirationService>();
builder.Services.AddHostedService<AutoCompleteService>();
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddControllers();
builder.Services.AddSignalR();
builder.Services.AddSingleton<OrderNotifications>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition(SwaggerBearerOperationFilter.SchemeName, new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Dán accessToken nhận được từ POST /api/auth/login."
    });
    options.OperationFilter<SwaggerBearerOperationFilter>();
});

// Exception handler (RFC 7807)
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// CORS cho Angular
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

builder.Services.AddHealthChecks()
    .AddNpgSql(builder.Configuration.GetConnectionString("DefaultConnection")!);

var app = builder.Build();

// Pipeline (thứ tự quan trọng)
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await DbInitializer.SeedAsync(dbContext, app.Configuration["SeedData:Mode"], app.Lifetime.ApplicationStopping);
}

app.UseHttpsRedirection();
app.UseCors("FrontendPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health");
app.MapHub<OrderHub>(OrderHub.Route, options => options.CloseOnAuthenticationExpiration = true);
app.MapControllers();

app.Run();
