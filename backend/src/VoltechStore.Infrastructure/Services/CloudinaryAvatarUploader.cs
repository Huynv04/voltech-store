using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Exceptions;

namespace VoltechStore.Infrastructure.Services;

public sealed class CloudinaryAvatarUploader(
    IConfiguration configuration,
    ILogger<CloudinaryAvatarUploader> logger) : IAvatarUploader
{
    public async Task<string> UploadAsync(int userId, Stream image, string extension, CancellationToken ct)
    {
        var cloudName = configuration["Cloudinary:CloudName"];
        var apiKey = configuration["Cloudinary:ApiKey"];
        var apiSecret = configuration["Cloudinary:ApiSecret"];
        if (string.IsNullOrWhiteSpace(cloudName) ||
            string.IsNullOrWhiteSpace(apiKey) ||
            string.IsNullOrWhiteSpace(apiSecret))
        {
            throw new AvatarUploadException("Dịch vụ lưu ảnh chưa được cấu hình.");
        }

        var cloudinary = new Cloudinary(new Account(cloudName, apiKey, apiSecret));
        var upload = new ImageUploadParams
        {
            File = new FileDescription($"avatar.{extension}", image),
            Folder = "users/avatars",
            PublicId = $"{userId}-{Guid.NewGuid():N}",
            Format = "webp",
            Transformation = new Transformation().Width(512).Height(512).Crop("fill").Gravity("auto")
        };

        ImageUploadResult result;
        try
        {
            result = await cloudinary.UploadAsync(upload, ct);
        }
        catch (HttpRequestException)
        {
            throw new AvatarUploadException("Không thể kết nối đến dịch vụ lưu ảnh.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AvatarUploadException("Dịch vụ lưu ảnh phản hồi quá chậm.");
        }

        if (result.Error is not null || result.SecureUrl is not { Scheme: "https" } url)
        {
            var reason = result.Error is null
                ? "MissingHttpsUrl"
                : ClassifyError(result.Error.Message);
            logger.LogWarning(
                "Cloudinary avatar upload failed. Upstream HTTP status: {CloudinaryStatus}. Reason: {CloudinaryReason}.",
                (int)result.StatusCode, reason);
            throw new AvatarUploadException("Dịch vụ lưu ảnh không thể xử lý ảnh avatar.");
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
