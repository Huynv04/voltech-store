namespace VoltechStore.Application.Interfaces;

public interface IProductImageUploader
{
    Task<string> UploadAsync(int productId, Stream image, string extension, CancellationToken ct);
}
