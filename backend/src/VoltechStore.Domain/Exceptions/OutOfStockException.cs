namespace VoltechStore.Domain.Exceptions;

public class OutOfStockException(int productId, string productName)
    : Exception($"Sản phẩm '{productName}' (ID: {productId}) không đủ tồn kho.")
{
    public int ProductId { get; } = productId;
}