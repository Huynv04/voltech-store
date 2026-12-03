namespace VoltechStore.Application.Interfaces;

public interface IDeliveryProofAccess
{
    string CreatePreviewUrl(int orderId, string storedUrl);
}
