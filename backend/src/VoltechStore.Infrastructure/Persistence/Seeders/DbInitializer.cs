using Microsoft.EntityFrameworkCore;
using VoltechStore.Domain.Entities;
using VoltechStore.Domain.Enums;

namespace VoltechStore.Infrastructure.Persistence.Seeders;

public static class DbInitializer
{
    private static readonly (string Slug, string Name, string Description)[] DemoCategories =
    [
        ("laptop", "Laptop", "Laptop văn phòng, gaming và lập trình"),
        ("tai-nghe-am-thanh", "Tai nghe & Âm thanh", "Tai nghe chống ồn, loa Bluetooth"),
        ("phu-kien-gaming-gear", "Phụ kiện & Gaming Gear", "Bàn phím cơ, chuột không dây, hub chuyển đổi")
    ];

    public static async Task SeedAsync(AppDbContext context, string? mode, CancellationToken ct = default)
    {
        var seedMode = (mode ?? "Demo").Trim().ToLowerInvariant();
        if (seedMode is not ("none" or "demo" or "benchmark"))
            throw new InvalidOperationException("SeedData:Mode phải là None, Demo hoặc Benchmark.");

        await context.Database.MigrateAsync(ct);
        if (seedMode == "none")
            return;

        await using (var transaction = await context.Database.BeginTransactionAsync(ct))
        {
            // Các instance dùng cùng DB không chèn trùng tập dữ liệu khi khởi động đồng thời.
            await context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(741802631)", ct);
            await SeedUsersAsync(context, ct);

            var categories = seedMode == "benchmark"
                ? DemoCategories.Concat(BenchmarkCatalogSeeder.Categories)
                : DemoCategories;
            var categoryIds = await SeedCategoriesAsync(context, categories, ct);

            if (seedMode == "demo")
                await DemoCatalogSeeder.SeedAsync(context, categoryIds, ct);
            else
                await BenchmarkCatalogSeeder.SeedAsync(context, categoryIds, ct);

            await transaction.CommitAsync(ct);
        }

        if (seedMode == "benchmark")
            await context.Database.ExecuteSqlRawAsync("ANALYZE products, product_images", ct);
    }

    private static async Task SeedUsersAsync(AppDbContext context, CancellationToken ct)
    {
        (string Email, string Password, string Name, string Phone, UserRole Role)[] accounts =
        [
            ("admin@volttech.vn", "Admin@123", "VoltTech Admin", "0901000001", UserRole.Admin),
            ("shipper@volttech.vn", "Shipper@123", "Nguyễn Văn Giao", "0901000002", UserRole.Shipper),
            ("customer@volttech.vn", "Customer@123", "Trần Minh Khách", "0901000003", UserRole.Customer)
        ];
        var emails = accounts.Select(a => a.Email).ToArray();
        var existing = await context.Users.Where(u => emails.Contains(u.Email)).Select(u => u.Email).ToListAsync(ct);
        foreach (var account in accounts.Where(a => !existing.Contains(a.Email)))
        {
            context.Users.Add(new User
            {
                Email = account.Email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(account.Password, 12),
                FullName = account.Name,
                PhoneNumber = account.Phone,
                Role = account.Role
            });
        }

        await context.SaveChangesAsync(ct);
    }

    private static async Task<Dictionary<string, int>> SeedCategoriesAsync(
        AppDbContext context, IEnumerable<(string Slug, string Name, string Description)> categories,
        CancellationToken ct)
    {
        var definitions = categories.ToList();
        var slugs = definitions.Select(c => c.Slug).ToArray();
        var existing = await context.Categories.Where(c => slugs.Contains(c.Slug))
            .ToDictionaryAsync(c => c.Slug, ct);
        foreach (var definition in definitions)
        {
            if (existing.ContainsKey(definition.Slug))
                continue;

            var category = new Category
            {
                Slug = definition.Slug,
                Name = definition.Name,
                Description = definition.Description
            };
            context.Categories.Add(category);
            existing.Add(category.Slug, category);
        }

        await context.SaveChangesAsync(ct);
        return existing.ToDictionary(pair => pair.Key, pair => pair.Value.Id);
    }
}
