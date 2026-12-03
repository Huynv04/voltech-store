using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using VoltechStore.Domain.Exceptions;

namespace VoltechStore.Api.Middlewares;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title) = exception switch
        {
            OutOfStockException => (StatusCodes.Status409Conflict, "Hết hàng"),       // phải đứng trước ConflictException nếu nó kế thừa
            ConflictException => (StatusCodes.Status409Conflict, "Xung đột dữ liệu"),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Không có quyền"),
            AvatarUploadException => (StatusCodes.Status502BadGateway, "Lỗi dịch vụ lưu ảnh"),
            DomainException => (StatusCodes.Status422UnprocessableEntity, "Lỗi nghiệp vụ"),
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Không tìm thấy tài nguyên"),
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "Chưa xác thực"),
            ArgumentException => (StatusCodes.Status400BadRequest, "Dữ liệu đầu vào không hợp lệ"),
            _ => (StatusCodes.Status500InternalServerError, "Lỗi hệ thống")
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception occurred: {Message}", exception.Message);
        else
            logger.LogWarning("Handled exception ({StatusCode}): {Message}", statusCode, exception.Message);

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = statusCode == StatusCodes.Status500InternalServerError
                ? "Đã xảy ra lỗi không mong muốn. Vui lòng thử lại sau."
                : exception.Message,
            Instance = httpContext.Request.Path
        };

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        return true;
    }
}
