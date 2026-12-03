using Microsoft.EntityFrameworkCore;
using VoltechStore.Domain.Entities;

namespace VoltechStore.Infrastructure.Persistence.Seeders;

internal static class DemoCatalogSeeder
{
    public static async Task SeedAsync(AppDbContext context, Dictionary<string, int> categoryIds, CancellationToken ct)
    {
        var laptop = categoryIds["laptop"];
        var audio = categoryIds["tai-nghe-am-thanh"];
        var gear = categoryIds["phu-kien-gaming-gear"];
        (int CategoryId, string Name, string Slug, string Sku, decimal Price, decimal? Discount, int Stock)[] catalog =
        [
            (laptop, "MacBook Pro 14 M4 16GB/512GB", "macbook-pro-14-m4-16gb-512gb", "VT-MBP14-M4-512", 39990000, 37990000, 15),
            (laptop, "Lenovo ThinkPad T14 Gen 5", "demo-thinkpad-t14", "VT-DEMO-T14", 26990000, 24990000, 13),
            (laptop, "ASUS Zenbook 14 OLED", "demo-zenbook-14", "VT-DEMO-ZB14", 24990000, null, 10),
            (laptop, "Acer Aspire 5", "demo-aspire-5", "VT-DEMO-A5", 13990000, null, 9),
            (laptop, "Dell Inspiron 14", "demo-inspiron-14", "VT-DEMO-IN14", 16990000, null, 6),
            (laptop, "HP Pavilion 15", "demo-pavilion-15", "VT-DEMO-PV15", 15990000, 14990000, 12),
            (laptop, "MSI Katana 15", "demo-katana-15", "VT-DEMO-KT15", 27990000, null, 0),
            (audio, "Sony WH-1000XM5 Wireless", "sony-wh-1000xm5-wireless", "VT-SONY-XM5-BLK", 8490000, 7490000, 30),
            (audio, "JBL Flip 6", "demo-jbl-flip-6", "VT-DEMO-JBL6", 2490000, 2190000, 23),
            (audio, "Soundcore Liberty 4 NC", "demo-liberty-4-nc", "VT-DEMO-L4NC", 1890000, null, 21),
            (audio, "Marshall Emberton II", "demo-emberton-2", "VT-DEMO-EM2", 3890000, null, 11),
            (audio, "Edifier R1280DB", "demo-edifier-r1280db", "VT-DEMO-R1280", 2790000, 2590000, 10),
            (audio, "Jabra Elite 8 Active", "demo-jabra-elite-8", "VT-DEMO-JE8", 3290000, null, 0),
            (gear, "Keychron Q1 Pro Mechanical Keyboard", "keychron-q1-pro-mechanical-keyboard", "VT-KEY-Q1PRO-BLK", 4590000, null, 25),
            (gear, "Logitech MX Master 3S", "demo-mx-master-3s", "VT-DEMO-MX3S", 2390000, 2190000, 18),
            (gear, "Razer DeathAdder V3", "demo-deathadder-v3", "VT-DEMO-DA3", 1590000, null, 16),
            (gear, "Anker USB-C Hub 7-in-1", "demo-anker-hub-7", "VT-DEMO-HUB7", 990000, null, 27),
            (gear, "Samsung T7 Shield 1TB", "demo-samsung-t7-1tb", "VT-DEMO-T7", 2490000, 2290000, 14),
            (gear, "UGREEN GaN 65W", "demo-ugreen-65w", "VT-DEMO-U65", 790000, null, 35),
            (gear, "Corsair MM300 Pro", "demo-corsair-mm300", "VT-DEMO-MM300", 590000, null, 20)
        ];
        var slugs = catalog.Select(p => p.Slug).ToArray();
        var skus = catalog.Select(p => p.Sku).ToArray();
        var existing = await context.Products.IgnoreQueryFilters()
            .Where(p => slugs.Contains(p.Slug) || skus.Contains(p.Sku))
            .Select(p => new { p.Slug, p.Sku }).ToListAsync(ct);
        var existingSlugs = existing.Select(p => p.Slug).ToHashSet();
        var existingSkus = existing.Select(p => p.Sku).ToHashSet();

        foreach (var row in catalog)
        {
            if (existingSlugs.Contains(row.Slug) || existingSkus.Contains(row.Sku))
                continue;

            context.Products.Add(new Product
            {
                CategoryId = row.CategoryId,
                Name = row.Name,
                Slug = row.Slug,
                Sku = row.Sku,
                Price = row.Price,
                DiscountPrice = row.Discount,
                StockQuantity = row.Stock,
                Description = $"Sản phẩm demo của VoltTech Store: {row.Name}.",
                ImageUrl = $"https://placehold.co/600x400?text={Uri.EscapeDataString(row.Name)}"
            });
        }

        await context.SaveChangesAsync(ct);
    }
}
