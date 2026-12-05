using Microsoft.EntityFrameworkCore;
using VoltechStore.Application.DTOs.Catalog;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Entities;

namespace VoltechStore.Application.Services.Catalog;

public sealed class ProductService(
    IAppDbContext db, IProductImageUploader uploader, IProductTextSearch textSearch)
{
    // Cột PostgreSQL sinh từ giá bán hiện tại để truy vấn được bằng index.
    public const string CatalogPriceProperty = "CatalogPrice";

    public async Task<ProductPage> ListAsync(ProductQuery filter, bool includeInactive, CancellationToken ct)
    {
        if (filter.MinPrice is < 0 || filter.MaxPrice is < 0 || filter.MinPrice > filter.MaxPrice)
            throw new ArgumentException("Khoảng giá không hợp lệ.");

        var query = VisibleProducts(includeInactive).AsNoTracking();
        if (filter.CategoryId is int categoryId)
            query = query.Where(p => p.CategoryId == categoryId);
        if (filter.MinPrice is decimal min)
            query = query.Where(p => EF.Property<decimal>(p, CatalogPriceProperty) >= min);
        if (filter.MaxPrice is decimal max)
            query = query.Where(p => EF.Property<decimal>(p, CatalogPriceProperty) <= max);
        if (filter.InStock is bool inStock)
            query = query.Where(p => (p.StockQuantity > 0) == inStock);
        if (includeInactive && filter.MaxStock is int maxStock)
            query = query.Where(p => p.StockQuantity <= maxStock);
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
            query = textSearch.Apply(query, filter.SearchTerm.Trim());

        var sorted = filter.Sort switch
        {
            null or "" or "newest" => query.OrderByDescending(p => p.CreatedAt),
            "priceAsc" => query.OrderBy(p => EF.Property<decimal>(p, CatalogPriceProperty)),
            "priceDesc" => query.OrderByDescending(p => EF.Property<decimal>(p, CatalogPriceProperty)),
            _ => throw new ArgumentException("Sort phải là newest, priceAsc hoặc priceDesc.")
        };
        var total = await query.CountAsync(ct);
        var products = await sorted.ThenByDescending(p => p.Id)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .Include(p => p.Images).ToListAsync(ct);
        return new ProductPage(products.Select(ToDto).ToList(), filter.Page, filter.PageSize, total);
    }

    public async Task<ProductDto> GetAsync(int id, bool includeInactive, CancellationToken ct)
        => ToDto(await FindAsync(id, includeInactive, ct));

    public async Task SetVisibilityAsync(int id, bool isActive, CancellationToken ct)
    {
        var updatedAt = DateTime.UtcNow;
        var updated = await VisibleProducts(true).Where(p => p.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.IsActive, isActive)
                .SetProperty(p => p.UpdatedAt, updatedAt), ct);
        if (updated == 0)
            throw new KeyNotFoundException("Không tìm thấy sản phẩm.");
    }

    public async Task<ProductDto> CreateAsync(SaveProductRequest request, CancellationToken ct)
    {
        await ValidateCategoryAsync(request.CategoryId, ct);
        var slug = CatalogSlug.FromName(request.Name, "product");
        var product = new Product { Slug = $"{slug[..Math.Min(slug.Length, 180)]}-{Guid.NewGuid():N}" };
        Apply(product, request);
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        return ToDto(product);
    }

    public async Task<ProductDto> UpdateAsync(int id, SaveProductRequest request, CancellationToken ct)
    {
        var product = await FindAsync(id, true, ct);
        if (product.CategoryId != request.CategoryId)
            await ValidateCategoryAsync(request.CategoryId, ct);

        Apply(product, request);
        await db.SaveChangesAsync(ct);
        return ToDto(product);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var product = await FindAsync(id, true, ct);
        product.IsDeleted = true;
        product.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<ProductDto> AddImageAsync(int id, Stream image, string extension, CancellationToken ct)
    {
        var product = await FindAsync(id, true, ct);
        var url = await uploader.UploadAsync(id, image, extension, ct);
        var order = product.Images.Count == 0 ? 0 : product.Images.Max(i => i.DisplayOrder) + 1;
        product.Images.Add(new ProductImage { ImageUrl = url, DisplayOrder = order });
        if (string.IsNullOrWhiteSpace(product.ImageUrl))
            product.ImageUrl = url;

        product.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return ToDto(product);
    }

    public async Task DeleteImageAsync(int id, int imageId, CancellationToken ct)
    {
        var product = await FindAsync(id, true, ct);
        var image = product.Images.SingleOrDefault(i => i.Id == imageId)
            ?? throw new KeyNotFoundException("Không tìm thấy ảnh của sản phẩm.");
        product.Images.Remove(image);
        db.ProductImages.Remove(image);
        if (product.ImageUrl == image.ImageUrl)
        {
            product.ImageUrl = product.Images.OrderBy(i => i.DisplayOrder).ThenBy(i => i.Id)
                .FirstOrDefault()?.ImageUrl ?? string.Empty;
        }

        product.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    private IQueryable<Product> VisibleProducts(bool includeInactive)
        => includeInactive ? db.Products : db.Products.Where(p => p.IsActive);

    private async Task<Product> FindAsync(int id, bool includeInactive, CancellationToken ct)
        => await VisibleProducts(includeInactive).Include(p => p.Images).SingleOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy sản phẩm.");

    private async Task ValidateCategoryAsync(int id, CancellationToken ct)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == id, ct))
            throw new ArgumentException("Danh mục không tồn tại.");
    }

    private static void Apply(Product product, SaveProductRequest request)
    {
        product.CategoryId = request.CategoryId;
        product.Name = request.Name.Trim();
        product.Sku = request.Sku;
        product.Price = request.Price;
        product.DiscountPrice = request.DiscountPrice;
        product.StockQuantity = request.StockQuantity;
        product.Description = request.Description?.Trim() ?? string.Empty;
        product.IsActive = request.IsActive;
        product.UpdatedAt = DateTime.UtcNow;
    }

    private static ProductDto ToDto(Product p)
        => new(p.Id, p.CategoryId, p.Name, p.Slug, p.Sku, p.Price, p.DiscountPrice, p.StockQuantity,
            p.IsActive, p.Description, p.ImageUrl, p.Images.OrderBy(i => i.DisplayOrder).ThenBy(i => i.Id)
                .Select(i => new ProductImageDto(i.Id, i.ImageUrl, i.DisplayOrder)).ToList());
}
