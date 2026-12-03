namespace VoltechStore.Application.DTOs.Auth;
public record UserInfoDto(
int Id,
string Email,
string FullName,
string PhoneNumber,
string Role,
string? AvatarUrl
);