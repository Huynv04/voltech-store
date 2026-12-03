using VoltechStore.Domain.Entities;

namespace VoltechStore.Application.Interfaces;

public interface IProductTextSearch
{
    IQueryable<Product> Apply(IQueryable<Product> products, string term);
}
