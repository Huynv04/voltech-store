using Microsoft.EntityFrameworkCore;
using VoltechStore.Application.DTOs.Auth;
using VoltechStore.Application.DTOs.Users;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Entities;

namespace VoltechStore.Application.Services;

public sealed class UserProfileService(IAppDbContext db, IAvatarUploader avatarUploader)
{
    public async Task<UserInfoDto> GetAsync(int userId, CancellationToken ct)
        => ToDto(await FindUserAsync(userId, ct));

    public async Task<UserInfoDto> UpdateAsync(int userId, UpdateProfileRequest request, CancellationToken ct)
    {
        var user = await FindUserAsync(userId, ct);
        if (request.FullName is not null)
            user.FullName = request.FullName.Trim();
        if (request.PhoneNumber is not null)
            user.PhoneNumber = request.PhoneNumber.Trim();

        await db.SaveChangesAsync(ct);
        return ToDto(user);
    }

    public async Task<UserInfoDto> UpdateAvatarAsync(
        int userId, Stream image, string extension, CancellationToken ct)
    {
        var user = await FindUserAsync(userId, ct);
        user.AvatarUrl = await avatarUploader.UploadAsync(userId, image, extension, ct);
        await db.SaveChangesAsync(ct);
        return ToDto(user);
    }

    private async Task<User> FindUserAsync(int userId, CancellationToken ct)
        => await db.Users.SingleOrDefaultAsync(u => u.Id == userId, ct)
           ?? throw new KeyNotFoundException("Không tìm thấy tài khoản.");

    private static UserInfoDto ToDto(User user)
        => new(user.Id, user.Email, user.FullName, user.PhoneNumber, user.Role.ToString(), user.AvatarUrl);
}
