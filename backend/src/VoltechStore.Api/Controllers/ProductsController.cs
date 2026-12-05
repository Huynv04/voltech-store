using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VoltechStore.Api.Extensions;
using VoltechStore.Application.DTOs.Catalog;
using VoltechStore.Application.Services.Catalog;
using VoltechStore.Domain.Enums;

namespace VoltechStore.Api.Controllers;

[ApiController]
[Authorize(Roles = nameof(UserRole.Admin))]
[Route("api/products")]
public sealed class ProductsController(
    ProductService products, IValidator<SaveProductRequest> validator) : ControllerBase
{
    private const int MaxImageBytes = 5 * 1024 * 1024;
    private const int MaxRequestBytes = MaxImageBytes + 64 * 1024;

    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<ProductPage>> List([FromQuery] ProductQuery query, CancellationToken ct)
        => Ok(await products.ListAsync(query, false, ct));

    [AllowAnonymous]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProductDto>> Get(int id, CancellationToken ct)
        => Ok(await products.GetAsync(id, false, ct));

    [HttpGet("admin")]
    public async Task<ActionResult<ProductPage>> ListForAdmin([FromQuery] ProductQuery query, CancellationToken ct)
        => Ok(await products.ListAsync(query, true, ct));

    [HttpGet("admin/{id:int}")]
    public async Task<ActionResult<ProductDto>> GetForAdmin(int id, CancellationToken ct)
        => Ok(await products.GetAsync(id, true, ct));

    [HttpPost]
    public async Task<ActionResult<ProductDto>> Create(SaveProductRequest request, CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));

        var product = await products.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetForAdmin), new { id = product.Id }, product);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ProductDto>> Update(int id, SaveProductRequest request, CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));

        return Ok(await products.UpdateAsync(id, request, ct));
    }

    [HttpPatch("{id:int}/visibility")]
    public async Task<IActionResult> SetVisibility(int id, ProductVisibilityRequest request, CancellationToken ct)
    {
        await products.SetVisibilityAsync(id, request.IsActive!.Value, ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await products.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/images")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public async Task<ActionResult<ProductDto>> AddImage(int id, IFormFile file, CancellationToken ct)
    {
        if (file.Length == 0)
            return Problem(statusCode: 400, detail: "Ảnh sản phẩm không được để trống.");
        if (file.Length > MaxImageBytes)
            return Problem(statusCode: 413, detail: "Ảnh sản phẩm không được vượt quá 5 MB.");

        await using var image = file.OpenReadStream();
        var extension = await UploadImageFormat.DetectAsync(image, ct);
        if (extension is null)
            return Problem(statusCode: 415, detail: "Chỉ hỗ trợ ảnh JPEG, PNG hoặc WebP.");

        return Ok(await products.AddImageAsync(id, image, extension, ct));
    }

    [HttpDelete("{id:int}/images/{imageId:int}")]
    public async Task<IActionResult> DeleteImage(int id, int imageId, CancellationToken ct)
    {
        await products.DeleteImageAsync(id, imageId, ct);
        return NoContent();
    }
}
