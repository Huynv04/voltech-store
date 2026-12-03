using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Exceptions;

namespace VoltechStore.Infrastructure.Services;

public sealed class CloudinaryImageUploader(
    IConfiguration configuration,
    ILogger<CloudinaryImageUploader> logger) : IAvatarUploader, IProductImageUploader
{
    Task<string> IAvatarUploader.UploadAsync(int userId, Stream image, string extension, CancellationToken ct)
        => UploadAsync("users/avatars", userId, image, extension,
            new Transformation().Width(512).Height(512).Crop("fill").Gravity("auto"), ct);

    Task<string> IProductImageUploader.UploadAsync(int productId, Stream image, string extension, CancellationToken ct)
        => UploadAsync($"products/{productId}", productId, image, extension,
            new Transformation().Width(1600).Height(1600).Crop("limit"), ct);

    private async Task<string> UploadAsync(
        string folder, int ownerId, Stream image, string extension, Transformation transformation, CancellationToken ct)
    {
        var cloudName = configuration["Cloudinary:CloudName"];
        var apiKey = configuration["Cloudinary:ApiKey"];
        var apiSecret = configuration["Cloudinary:ApiSecret"];
        if (string.IsNullOrWhiteSpace(cloudName) ||
            string.IsNullOrWhiteSpace(apiKey) ||
            string.IsNullOrWhiteSpace(apiSecret))
        {
            throw new ImageUploadException("Dịch vụ lưu ảnh chưa được cấu hình.");
        }

        var cloudinary = new Cloudinary(new Account(cloudName, apiKey, apiSecret));
        var upload = new ImageUploadParams
        {
            File = new FileDescription($"image.{extension}", image),
            Folder = folder,
            PublicId = $"{ownerId}-{Guid.NewGuid():N}",
            Format = "webp",
            Transformation = transformation
        };

        ImageUploadResult result;
        try
        {
            result = await cloudinary.UploadAsync(upload, ct);
        }
        catch (HttpRequestException)
        {
            throw new ImageUploadException("Không thể kết nối đến dịch vụ lưu ảnh.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ImageUploadException("Dịch vụ lưu ảnh phản hồi quá chậm.");
        }

        if (result.Error is not null || result.SecureUrl is not { Scheme: "https" } url)
        {
            var reason = result.Error is null
                ? "MissingHttpsUrl"
                : ClassifyError(result.Error.Message);
            logger.LogWarning(
                "Cloudinary image upload failed. Upstream HTTP status: {CloudinaryStatus}. Reason: {CloudinaryReason}.",
                (int)result.StatusCode, reason);
            throw new ImageUploadException("Dịch vụ lưu ảnh không thể xử lý ảnh.");
        }

        return url.AbsoluteUri;
    }

    private static string ClassifyError(string? message)
    {
        if (message?.Contains("signature", StringComparison.OrdinalIgnoreCase) == true)
            return "SignatureRejected";
        if (message?.Contains("api_key", StringComparison.OrdinalIgnoreCase) == true ||
            message?.Contains("api key", StringComparison.OrdinalIgnoreCase) == true ||
            message?.Contains("cloud name", StringComparison.OrdinalIgnoreCase) == true ||
            message?.Contains("cloud_name", StringComparison.OrdinalIgnoreCase) == true)
            return "CredentialsOrCloudNameRejected";
        if (message?.Contains("transformation", StringComparison.OrdinalIgnoreCase) == true)
            return "TransformationRejected";
        if (message?.Contains("image", StringComparison.OrdinalIgnoreCase) == true)
            return "ImageRejected";

        return "ProviderRejectedUpload";
    }
}
