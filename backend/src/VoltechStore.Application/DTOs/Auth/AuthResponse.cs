namespace VoltechStore.Application.DTOs.Auth;
public record AuthResponse(
string AccessToken,
string RefreshToken,
DateTime ExpiresAt,
UserInfoDto User
);