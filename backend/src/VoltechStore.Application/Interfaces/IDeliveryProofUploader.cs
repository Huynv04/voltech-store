namespace VoltechStore.Application.Interfaces;

public sealed record DeliveryProofUpload(Func<Stream> OpenReadStream, string Extension);
public sealed record UploadedDeliveryProof(string Url, string PublicId);

public interface IDeliveryProofUploader
{
    Task<UploadedDeliveryProof> UploadAsync(int orderId, DeliveryProofUpload file, CancellationToken ct);
    Task DeleteAsync(UploadedDeliveryProof image, CancellationToken ct);
}
