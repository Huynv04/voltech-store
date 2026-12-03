using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VoltechStore.Api.Extensions;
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
        var extension = await UploadImageFormat.DetectAsync(image, ct);
        if (extension is null)
            return Problem(statusCode: 415, detail: "Chỉ hỗ trợ ảnh JPEG, PNG hoặc WebP.");

        return Ok(await profiles.UpdateAvatarAsync(userId, image, extension, ct));
    }

    private int GetUserId()
    {
        if (int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) && userId > 0)
            return userId;

        throw new UnauthorizedAccessException("Token không có ID tài khoản hợp lệ.");
    }

}
