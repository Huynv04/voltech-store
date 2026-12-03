using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using VoltechStore.Application.DTOs.Auth;
using VoltechStore.Application.Interfaces;
using VoltechStore.Domain.Entities;
using VoltechStore.Domain.Enums;
using VoltechStore.Domain.Exceptions;

namespace VoltechStore.Application.Services.Auth;

public class AuthService(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator jwtTokenGenerator) : IAuthService
{
    private const string InvalidCredentialsMessage = "Email hoặc mật khẩu không đúng.";
    private const string SessionExpiredMessage = "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.";
    private const string AccountLockedMessage = "Tài khoản đã bị khóa. Vui lòng liên hệ quản trị viên.";

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);

        var emailTaken = await db.Users.AnyAsync(u => u.Email == email, cancellationToken);
        if (emailTaken)
            throw new ConflictException("Email đã được sử dụng.");

        var user = new User
        {
            Email = email,
            PasswordHash = passwordHasher.Hash(request.Password),
            FullName = request.FullName.Trim(),
            PhoneNumber = request.PhoneNumber.Trim(),
            Role = UserRole.Customer,
            IsActive = true
        };

        db.Users.Add(user);
        // Lưu trước để user.Id có giá trị trước khi phát token (claim NameIdentifier)
        await db.SaveChangesAsync(cancellationToken);

        var response = IssueSession(user);
        await db.SaveChangesAsync(cancellationToken);
        return response;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is null || !passwordHasher.Verify(request.Password, user.PasswordHash))
            throw new UnauthorizedAccessException(InvalidCredentialsMessage);

        if (!user.IsActive)
            throw new ForbiddenException(AccountLockedMessage);

        var response = IssueSession(user);
        await db.SaveChangesAsync(cancellationToken);
        return response;
    }

    public async Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        var hash = HashToken(request.RefreshToken);
        var user = await db.Users.FirstOrDefaultAsync(u => u.RefreshToken == hash, cancellationToken);

        if (user is null || user.RefreshTokenExpiresAt is null || user.RefreshTokenExpiresAt <= DateTime.UtcNow)
            throw new UnauthorizedAccessException(SessionExpiredMessage);

        if (!user.IsActive)
        {
            RevokeSession(user);
            await db.SaveChangesAsync(cancellationToken);
            throw new ForbiddenException(AccountLockedMessage);
        }

        // Xoay vòng: phát cặp token mới, token cũ mất hiệu lực
        var response = IssueSession(user);
        await db.SaveChangesAsync(cancellationToken);
        return response;
    }

    public async Task LogoutAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
            return;

        RevokeSession(user);
        await db.SaveChangesAsync(cancellationToken);
    }

    private AuthResponse IssueSession(User user)
    {
        var (accessToken, accessExpiresAt) = jwtTokenGenerator.GenerateAccessToken(user);
        var (refreshToken, refreshExpiresAt) = jwtTokenGenerator.GenerateRefreshToken();

        user.RefreshToken = HashToken(refreshToken);
        user.RefreshTokenExpiresAt = refreshExpiresAt;

        return new AuthResponse(
            accessToken,
            refreshToken,
            accessExpiresAt,
            new UserInfoDto(
                user.Id,
                user.Email,
                user.FullName,
                user.PhoneNumber,
                user.Role.ToString(),
                user.AvatarUrl));
    }

    private static void RevokeSession(User user)
    {
        user.RefreshToken = null;
        user.RefreshTokenExpiresAt = null;
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}