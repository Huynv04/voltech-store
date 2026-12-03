using Bogus;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace VoltechStore.Infrastructure.Persistence.Seeders;

internal static class BenchmarkCatalogSeeder
{
    private const int ProductCount = 100_000;
    private const string SlugPrefix = "benchmark-seed-";

    internal static readonly (string Slug, string Name, string Description)[] Categories =
    [
        ("benchmark-mon-hinh", "Màn hình", "Màn hình benchmark"),
        ("benchmark-luu-tru", "Lưu trữ", "Ổ cứng và SSD benchmark"),
        ("benchmark-mang", "Thiết bị mạng", "Router và thiết bị mạng benchmark"),
        ("benchmark-dien-thoai", "Điện thoại", "Điện thoại benchmark"),
        ("benchmark-may-tinh-bang", "Máy tính bảng", "Máy tính bảng benchmark"),
        ("benchmark-camera", "Camera", "Camera benchmark"),
        ("benchmark-may-in", "Máy in", "Máy in benchmark")
    ];

    private static readonly (string Slug, string[] Models, int MinThousands, int MaxThousands)[] Groups =
    [
        ("laptop", ["Lenovo ThinkPad T14", "ASUS Zenbook 14", "Dell Latitude 5450", "HP Pavilion 15"], 8000, 50000),
        ("tai-nghe-am-thanh", ["Sony WH-1000XM5", "JBL Flip 6", "Edifier R1280DB"], 300, 10000),
        ("phu-kien-gaming-gear", ["Keychron K8", "Logitech MX Master", "Anker USB-C Hub"], 100, 5000),
        ("benchmark-mon-hinh", ["LG UltraGear", "Dell UltraSharp", "ASUS ProArt"], 2000, 25000),
        ("benchmark-luu-tru", ["Samsung 990 Pro", "WD Black", "Kingston KC3000"], 400, 9000),
        ("benchmark-mang", ["TP-Link Archer", "ASUS RT-AX", "Ubiquiti UniFi"], 300, 9000),
        ("benchmark-dien-thoai", ["Samsung Galaxy", "Google Pixel", "Apple iPhone"], 2000, 40000),
        ("benchmark-may-tinh-bang", ["Apple iPad", "Samsung Galaxy Tab", "Lenovo Tab"], 3000, 30000),
        ("benchmark-camera", ["Canon EOS", "Sony Alpha", "Fujifilm X"], 1500, 60000),
        ("benchmark-may-in", ["Canon PIXMA", "Epson EcoTank", "Brother Laser"], 1500, 15000)
    ];

    public static async Task SeedAsync(AppDbContext context, Dictionary<string, int> categoryIds, CancellationToken ct)
    {
        var existing = await context.Products.IgnoreQueryFilters()
            .Where(p => p.Slug.StartsWith(SlugPrefix) || p.Sku.StartsWith("VT-BENCH-"))
            .Select(p => new { p.Slug, p.Sku }).ToListAsync(ct);
        var existingSlugs = existing.Select(p => p.Slug).ToHashSet();
        var existingSkus = existing.Select(p => p.Sku).ToHashSet();
        var groups = Groups.Select(g => (CategoryId: categoryIds[g.Slug], g.Models, g.MinThousands, g.MaxThousands))
            .ToArray();
        var faker = new Faker("en") { Random = new Randomizer(741802631) };
        var epoch = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var connection = (NpgsqlConnection)context.Database.GetDbConnection();

        await using var writer = await connection.BeginBinaryImportAsync("""
            COPY products (category_id, name, slug, sku, price, discount_price, stock_quantity,
                           is_active, is_deleted, description, image_url, created_at, updated_at)
            FROM STDIN (FORMAT BINARY)
            """, ct);

        for (var i = 1; i <= ProductCount; i++)
        {
            var group = groups[(i - 1) % groups.Length];
            var model = faker.PickRandom(group.Models);
            var color = faker.Commerce.Color();
            var price = faker.Random.Int(group.MinThousands, group.MaxThousands) * 1000m;
            var hasDiscount = faker.Random.Bool(0.3f);
            var stock = faker.Random.Bool(0.08f) ? 0 : faker.Random.Int(1, 150);
            var active = !faker.Random.Bool(0.03f);
            var slug = $"{SlugPrefix}{i:D6}";
            var sku = $"VT-BENCH-{i:D6}";
            if (existingSlugs.Contains(slug) || existingSkus.Contains(sku))
                continue;

            var timestamp = epoch.AddMinutes(i);
            await writer.StartRowAsync(ct);
            await writer.WriteAsync(group.CategoryId, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync($"{model} {color} {i:D6}", NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(slug, NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(sku, NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(price, NpgsqlDbType.Numeric, ct);
            if (hasDiscount)
                await writer.WriteAsync(price * 0.9m, NpgsqlDbType.Numeric, ct);
            else
                await writer.WriteNullAsync(ct);
            await writer.WriteAsync(stock, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(active, NpgsqlDbType.Boolean, ct);
            await writer.WriteAsync(false, NpgsqlDbType.Boolean, ct);
            await writer.WriteAsync($"Dữ liệu benchmark VoltTech Store: {model}.", NpgsqlDbType.Text, ct);
            await writer.WriteAsync(string.Empty, NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(timestamp, NpgsqlDbType.TimestampTz, ct);
            await writer.WriteAsync(timestamp, NpgsqlDbType.TimestampTz, ct);
        }

        await writer.CompleteAsync(ct);
    }
}
