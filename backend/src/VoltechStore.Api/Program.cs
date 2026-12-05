using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using Npgsql;
using Serilog;
using Serilog.Formatting.Json;
using VoltechStore.Api.Extensions;
using VoltechStore.Api.Hubs;
using VoltechStore.Api.Middlewares;
using VoltechStore.Api.Workers;
using VoltechStore.Application;
using VoltechStore.Infrastructure;
using VoltechStore.Infrastructure.Persistence;
using VoltechStore.Infrastructure.Persistence.Seeders;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((context, logging) =>
{
    logging.Enrich.FromLogContext()
        .MinimumLevel.Override("Microsoft.AspNetCore", Serilog.Events.LogEventLevel.Warning)
        .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", Serilog.Events.LogEventLevel.Warning);

    if (context.HostingEnvironment.IsDevelopment())
        logging.WriteTo.Console();
    else
        logging.WriteTo.Console(new JsonFormatter(renderMessage: true));
});

if (builder.Configuration["Database:Password"] is { } databasePassword)
{
    var connection = new NpgsqlConnectionStringBuilder(builder.Configuration.GetConnectionString("DefaultConnection"))
    {
        Password = databasePassword
    };
    builder.Configuration["ConnectionStrings:DefaultConnection"] = connection.ConnectionString;
}

var behindProxy = builder.Configuration.GetValue<bool>("ReverseProxy:Enabled");
if (behindProxy)
{
    var proxyAddress = IPAddress.Parse(builder.Configuration["ReverseProxy:Address"]
        ?? throw new InvalidOperationException("ReverseProxy:Address is required."));
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownProxies.Add(proxyAddress);
    });
}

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
    var corsOrigins = new List<string> { "http://localhost:4200" };
    var vercelOrigin = builder.Configuration["Cors:FrontendOrigin"];
    if (!string.IsNullOrWhiteSpace(vercelOrigin))
        corsOrigins.Add(vercelOrigin.Trim().TrimEnd('/'));
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins(corsOrigins.ToArray())
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

builder.Services.AddHealthChecks()
    .AddNpgSql(builder.Configuration.GetConnectionString("DefaultConnection")!);

var app = builder.Build();

// Pipeline (thứ tự quan trọng)
if (behindProxy)
    app.UseForwardedHeaders();
app.UseSerilogRequestLogging();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Database:InitializeOnStartup"))
{
    var seedMode = app.Configuration["SeedData:Mode"] ?? (app.Environment.IsDevelopment() ? "Demo" : "None");
    if (app.Environment.IsProduction() && !seedMode.Trim().Equals("None", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Production requires SeedData:Mode=None.");

    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await DbInitializer.SeedAsync(dbContext, seedMode, app.Lifetime.ApplicationStopping);
}

if (!behindProxy)
    app.UseHttpsRedirection();
app.UseCors("FrontendPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health");
app.MapHub<OrderHub>(OrderHub.Route, options => options.CloseOnAuthenticationExpiration = true);
app.MapControllers();

app.Run();

// Entry point for in-process HTTP and SignalR tests.
public partial class Program { }
