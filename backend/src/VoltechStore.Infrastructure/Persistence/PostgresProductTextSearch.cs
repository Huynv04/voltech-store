using Microsoft.EntityFrameworkCore;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Entities;

namespace VoltechStore.Infrastructure.Persistence;

public sealed class PostgresProductTextSearch : IProductTextSearch
{
    public IQueryable<Product> Apply(IQueryable<Product> products, string term)
    {
        // Người dùng tìm văn bản thường. Các ký tự wildcard của LIKE được escape.
        var literal = term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        var pattern = $"%{literal}%";
        return products.Where(p => EF.Functions.ILike(p.Name, pattern, "\\") ||
                                   EF.Functions.ILike(p.Sku, pattern, "\\"));
    }
}
