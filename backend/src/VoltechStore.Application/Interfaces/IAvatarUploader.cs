namespace VoltechStore.Application.Interfaces;

public interface IAvatarUploader
{
    Task<string> UploadAsync(int userId, Stream image, string extension, CancellationToken ct);
}
