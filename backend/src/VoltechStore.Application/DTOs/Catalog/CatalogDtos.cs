using System.ComponentModel.DataAnnotations;

namespace VoltechStore.Application.DTOs.Catalog;

public sealed record SaveCategoryRequest(string Name, string? Description);
public sealed record CategoryDto(int Id, string Name, string Slug, string? Description, int? ProductCount = null);
public sealed record ProductVisibilityRequest([Required] bool? IsActive);

public sealed record SaveProductRequest(
    int CategoryId, string Name, string Sku, decimal Price, decimal? DiscountPrice,
    int StockQuantity, string? Description, bool IsActive = true);

public sealed record ProductImageDto(int Id, string ImageUrl, int DisplayOrder);

public sealed record ProductDto(
    int Id, int CategoryId, string Name, string Slug, string Sku, decimal Price, decimal? DiscountPrice,
    int StockQuantity, bool IsActive, string Description, string ImageUrl,
    IReadOnlyList<ProductImageDto> Images);

public sealed record ProductPage(IReadOnlyList<ProductDto> Items, int Page, int PageSize, int TotalCount);

public sealed class ProductQuery
{
    [Range(1, 1_000_000)]
    public int Page { get; init; } = 1;
    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
    [Range(1, int.MaxValue)]
    public int? CategoryId { get; init; }
    [StringLength(100)]
    public string? SearchTerm { get; init; }
    public decimal? MinPrice { get; init; }
    public decimal? MaxPrice { get; init; }
    public bool? InStock { get; init; }
    [Range(0, 2147483647)]
    public int? MaxStock { get; init; }
    public string? Sort { get; init; }
}
