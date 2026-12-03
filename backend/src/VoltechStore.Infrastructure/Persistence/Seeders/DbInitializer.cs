using Microsoft.EntityFrameworkCore;
using VoltechStore.Domain.Entities;
using VoltechStore.Domain.Enums;

namespace VoltechStore.Infrastructure.Persistence.Seeders;

public static class DbInitializer
{
    public static async Task SeedAsync(AppDbContext context)
    {
        // Đảm bảo DB đã apply đủ migration mới nhất
        await context.Database.MigrateAsync();

        // 1. Seed 3 tài khoản mặc định (Admin, Shipper, Customer)
        if (!await context.Users.AnyAsync())
        {
            var users = new List<User>
            {
                new()
                {
                    Email = "admin@volttech.vn",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123", 12),
                    FullName = "VoltTech Admin",
                    PhoneNumber = "0901000001",
                    Role = UserRole.Admin
                },
                new()
                {
                    Email = "shipper@volttech.vn",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Shipper@123", 12),
                    FullName = "Nguyễn Văn Giao",
                    PhoneNumber = "0901000002",
                    Role = UserRole.Shipper
                },
                new()
                {
                    Email = "customer@volttech.vn",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Customer@123", 12),
                    FullName = "Trần Minh Khách",
                    PhoneNumber = "0901000003",
                    Role = UserRole.Customer
                }
            };

            context.Users.AddRange(users);
            await context.SaveChangesAsync();
        }

        // 2. Seed Danh mục & Sản phẩm mẫu
        if (!await context.Categories.AnyAsync())
        {
            var laptopCat = new Category
            {
                Name = "Laptop",
                Slug = "laptop",
                Description = "Laptop văn phòng, gaming và lập trình"
            };
            var audioCat = new Category
            {
                Name = "Tai nghe & Âm thanh",
                Slug = "tai-nghe-am-thanh",
                Description = "Tai nghe chống ồn, loa Bluetooth"
            };
            var gearCat = new Category
            {
                Name = "Phụ kiện & Gaming Gear",
                Slug = "phu-kien-gaming-gear",
                Description = "Bàn phím cơ, chuột không dây, hub chuyển đổi"
            };

            context.Categories.AddRange(laptopCat, audioCat, gearCat);
            await context.SaveChangesAsync();

            var products = new List<Product>
            {
                new()
                {
                    CategoryId = laptopCat.Id,
                    Name = "MacBook Pro 14 M4 16GB/512GB",
                    Slug = "macbook-pro-14-m4-16gb-512gb",
                    Sku = "VT-MBP14-M4-512",
                    Price = 39990000m,
                    DiscountPrice = 37990000m,
                    StockQuantity = 15,
                    Description = "Chip Apple M4, màn hình Liquid Retina XDR 120Hz.",
                    ImageUrl = "https://placehold.co/600x400?text=MacBook+Pro+14"
                },
                new()
                {
                    CategoryId = audioCat.Id,
                    Name = "Sony WH-1000XM5 Wireless",
                    Slug = "sony-wh-1000xm5-wireless",
                    Sku = "VT-SONY-XM5-BLK",
                    Price = 8490000m,
                    DiscountPrice = 7490000m,
                    StockQuantity = 30,
                    Description = "Tai nghe chụp tai chống ồn chủ động hàng đầu.",
                    ImageUrl = "https://placehold.co/600x400?text=Sony+WH-1000XM5"
                },
                new()
                {
                    CategoryId = gearCat.Id,
                    Name = "Keychron Q1 Pro Mechanical Keyboard",
                    Slug = "keychron-q1-pro-mechanical-keyboard",
                    Sku = "VT-KEY-Q1PRO-BLK",
                    Price = 4590000m,
                    StockQuantity = 25,
                    Description = "Bàn phím cơ khung nhôm CNC, kết nối Bluetooth 5.1 và Type-C.",
                    ImageUrl = "https://placehold.co/600x400?text=Keychron+Q1+Pro"
                }
            };

            context.Products.AddRange(products);
            await context.SaveChangesAsync();
        }
    }
}