using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Exceptions;

namespace VoltechStore.Infrastructure.Services;

public sealed class CloudinaryImageUploader(
    IConfiguration configuration,
    ILogger<CloudinaryImageUploader> logger) : IAvatarUploader, IProductImageUploader, IDeliveryProofUploader, IDeliveryProofAccess
{
    Task<string> IAvatarUploader.UploadAsync(int userId, Stream image, string extension, CancellationToken ct)
        => UploadAsync("users/avatars", userId, image, extension,
            new Transformation().Width(512).Height(512).Crop("fill").Gravity("auto"), ct);

    Task<string> IProductImageUploader.UploadAsync(int productId, Stream image, string extension, CancellationToken ct)
        => UploadAsync($"products/{productId}", productId, image, extension,
            new Transformation().Width(1600).Height(1600).Crop("limit"), ct);

    private async Task<string> UploadAsync(
        string folder, int ownerId, Stream image, string extension, Transformation transformation, CancellationToken ct)
        => (await UploadAssetAsync(folder, ownerId, image, extension, transformation, "upload", ct)).SecureUrl.AbsoluteUri;

    public async Task<UploadedDeliveryProof> UploadAsync(int orderId, DeliveryProofUpload file, CancellationToken ct)
    {
        await using var image = file.OpenReadStream();
        var result = await UploadAssetAsync($"orders/pod/{orderId}", orderId, image, file.Extension,
            new Transformation().Width(2400).Height(2400).Crop("limit"), "authenticated", ct);
        return new UploadedDeliveryProof(result.SecureUrl.AbsoluteUri, result.PublicId);
    }

    public async Task DeleteAsync(UploadedDeliveryProof image, CancellationToken ct)
    {
        var result = await CreateClient().DestroyAsync(new DeletionParams(image.PublicId)
        {
            Type = "authenticated",
            ResourceType = ResourceType.Image
        }).WaitAsync(ct);
        if (result.Error is not null || result.Result is not ("ok" or "not found"))
            throw new ImageUploadException("Không thể dọn ảnh PoD chưa được lưu.");
    }

    public string CreatePreviewUrl(int orderId, string storedUrl)
    {
        var cloud = configuration["Cloudinary:CloudName"];
        var folder = FormattableString.Invariant($"orders/pod/{orderId}");
        var prefix = $"/{Regex.Escape(cloud ?? string.Empty)}/image/authenticated/";
        var pattern = FormattableString.Invariant($@"\A{prefix}(?:s--[A-Za-z0-9_-]+--/)?(?:v[0-9]+/)?({folder}/{orderId}-[a-f0-9]{{32}})\.webp\z");
        if (!Uri.TryCreate(storedUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.Host != "res.cloudinary.com" || Regex.Match(uri.AbsolutePath, pattern) is not { Success: true } match)
            throw new ImageUploadException("Đường dẫn ảnh PoD không hợp lệ.");

        return CreateClient().DownloadPrivate(match.Groups[1].Value, attachment: false, format: "webp",
            type: "authenticated", expiresAt: DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds());
    }

    private Cloudinary CreateClient()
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

        return new Cloudinary(new Account(cloudName, apiKey, apiSecret));
    }

    private async Task<ImageUploadResult> UploadAssetAsync(
        string folder, int ownerId, Stream image, string extension,
        Transformation transformation, string type, CancellationToken ct)
    {
        var cloudinary = CreateClient();
        var upload = new ImageUploadParams
        {
            File = new FileDescription($"image.{extension}", image),
            Folder = folder,
            PublicId = $"{ownerId}-{Guid.NewGuid():N}",
            Format = "webp",
            Type = type,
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

        if (result.Error is not null || result.SecureUrl is not { Scheme: "https" } ||
            string.IsNullOrWhiteSpace(result.PublicId))
        {
            var reason = result.Error is null
                ? "MissingHttpsUrlOrPublicId"
                : ClassifyError(result.Error.Message);
            logger.LogWarning(
                "Cloudinary image upload failed. Upstream HTTP status: {CloudinaryStatus}. Reason: {CloudinaryReason}.",
                (int)result.StatusCode, reason);
            throw new ImageUploadException("Dịch vụ lưu ảnh không thể xử lý ảnh.");
        }

        return result;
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
