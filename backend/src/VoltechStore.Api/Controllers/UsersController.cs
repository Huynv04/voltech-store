using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VoltechStore.Application.DTOs.Auth;
using VoltechStore.Application.DTOs.Users;
using VoltechStore.Application.Services;

namespace VoltechStore.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/users")]
public sealed class UsersController(
    UserProfileService profiles,
    IValidator<UpdateProfileRequest> validator) : ControllerBase
{
    private const int MaxAvatarBytes = 2 * 1024 * 1024;
    private const int MaxRequestBytes = MaxAvatarBytes + 64 * 1024;

    [HttpGet("me")]
    public async Task<ActionResult<UserInfoDto>> GetMe(CancellationToken ct)
        => Ok(await profiles.GetAsync(GetUserId(), ct));

    [HttpPatch("me")]
    public async Task<ActionResult<UserInfoDto>> UpdateMe(UpdateProfileRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));

        return Ok(await profiles.UpdateAsync(userId, request, ct));
    }

    [HttpPatch("me/avatar")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public async Task<ActionResult<UserInfoDto>> UpdateAvatar(IFormFile file, CancellationToken ct)
    {
        var userId = GetUserId();
        if (file.Length == 0)
            return Problem(statusCode: 400, detail: "Ảnh avatar không được để trống.");
        if (file.Length > MaxAvatarBytes)
            return Problem(statusCode: 413, detail: "Ảnh avatar không được vượt quá 2 MB.");

        await using var image = file.OpenReadStream();
        var header = new byte[12];
        var count = await image.ReadAtLeastAsync(
            header, header.Length, false, ct);
        var extension = GetImageExtension(header.AsSpan(0, count));
        if (extension is null)
            return Problem(statusCode: 415, detail: "Chỉ hỗ trợ ảnh JPEG, PNG hoặc WebP.");

        image.Position = 0;
        return Ok(await profiles.UpdateAvatarAsync(userId, image, extension, ct));
    }

    private int GetUserId()
    {
        if (int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) && userId > 0)
            return userId;

        throw new UnauthorizedAccessException("Token không có ID tài khoản hợp lệ.");
    }

    private static string? GetImageExtension(ReadOnlySpan<byte> header)
    {
        ReadOnlySpan<byte> jpeg = [0xff, 0xd8, 0xff];
        ReadOnlySpan<byte> png = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];
        if (header.StartsWith(jpeg))
            return "jpg";
        if (header.StartsWith(png))
            return "png";
        if (header.Length >= 12 && header.StartsWith("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8))
            return "webp";

        return null;
    }
}
