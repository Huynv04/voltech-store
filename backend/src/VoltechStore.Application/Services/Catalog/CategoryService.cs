using Microsoft.EntityFrameworkCore;
using VoltechStore.Application.DTOs.Catalog;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Entities;

namespace VoltechStore.Application.Services.Catalog;

public sealed class CategoryService(IAppDbContext db)
{
    public Task<List<CategoryDto>> ListAsync(CancellationToken ct)
        => db.Categories.AsNoTracking().OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Slug, c.Description,
                db.Products.Count(p => p.CategoryId == c.Id))).ToListAsync(ct);

    public async Task<CategoryDto> GetAsync(int id, CancellationToken ct)
        => ToDto(await FindAsync(id, ct));

    public async Task<CategoryDto> CreateAsync(SaveCategoryRequest request, CancellationToken ct)
    {
        var category = new Category
        {
            Name = request.Name.Trim(),
            Slug = CatalogSlug.FromName(request.Name, $"category-{Guid.NewGuid():N}"),
            Description = request.Description?.Trim()
        };
        db.Categories.Add(category);
        await db.SaveChangesAsync(ct);
        return ToDto(category);
    }

    public async Task<CategoryDto> UpdateAsync(int id, SaveCategoryRequest request, CancellationToken ct)
    {
        var category = await FindAsync(id, ct);
        category.Name = request.Name.Trim();
        category.Description = request.Description?.Trim();
        await db.SaveChangesAsync(ct);
        return ToDto(category);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var category = await FindAsync(id, ct);
        if (await db.Products.IgnoreQueryFilters().AnyAsync(p => p.CategoryId == id, ct))
            throw new ArgumentException("Không thể xóa danh mục vì vẫn còn sản phẩm.");

        db.Categories.Remove(category);
        await db.SaveChangesAsync(ct);
    }

    private async Task<Category> FindAsync(int id, CancellationToken ct)
        => await db.Categories.SingleOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy danh mục.");

    private static CategoryDto ToDto(Category category)
        => new(category.Id, category.Name, category.Slug, category.Description);
}
